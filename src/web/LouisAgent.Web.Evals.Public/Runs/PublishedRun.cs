using System.Net;
using System.Net.Http.Json;
using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Evals.Contracts.Runs.Json;

namespace LouisAgent.Web.Evals.Public.Runs;

/// <summary>
/// Reads the run a site publishes with its own files, and the note beside it, from the site's own address, with the
/// run's own JSON options, strict as every reader of a run. A site with no such file has none.
/// </summary>
/// <remarks>
/// A Gateway (Fowler) over the two files, so the public pages ask one reader and never join an address by hand. A
/// file that is there but isn't a run is refused, never half-read, and a site that can't be reached throws, since a
/// page must not say "no run" when it only failed to ask. A client with no address, the server's own, asks nothing.
/// </remarks>
/// <param name="http">The site's client, on its own address.</param>
/// <param name="eval">The eval whose run the site publishes.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0049-nothing-is-compatible-before-a-sale.md">ADR 0049: nothing is compatible before a sale</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0134-an-eval-is-one-file-of-conversations.md">ADR 0134: an eval is one file of conversations</seealso>
public sealed class PublishedRun(HttpClient? http, string eval)
{
    /// <summary>The folder of the site's own files a run is published in.</summary>
    public const string Folder = "evals";

    /// <summary>The published run's file, under the site's own address.</summary>
    public string RunAddress => $"{Folder}/{Uri.EscapeDataString(eval)}.json";

    /// <summary>The note's file, beside the run's.</summary>
    public string NoteAddress => $"{Folder}/{Uri.EscapeDataString(eval)}.note.json";

    /// <summary>The run the site publishes; none when it publishes none.</summary>
    public Task<EvalRun?> FindRunAsync() => FindAsync<EvalRun>(RunAddress);

    /// <summary>The note beside the run: its commit and why it was picked; none when there is none.</summary>
    public Task<PublishedRunNote?> FindNoteAsync() => FindAsync<PublishedRunNote>(NoteAddress);

    /// <summary>One of the site's files, read strictly; none when the site doesn't have it or can't be asked.</summary>
    private async Task<T?> FindAsync<T>(string address) where T : class
    {
        // A client with no address is the server's own, with nowhere to ask.
        if (http?.BaseAddress is null) return null;

        using var answer = await http.GetAsync(address);
        if (answer.StatusCode == HttpStatusCode.NotFound) return null;

        answer.EnsureSuccessStatusCode();
        return await answer.Content.ReadFromJsonAsync<T>(RunJson.Options);
    }
}
