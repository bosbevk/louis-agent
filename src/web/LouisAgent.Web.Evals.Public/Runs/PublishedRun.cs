using System.Text.Json;
using LouisAgent.Api.Contracts.Site;
using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Evals.Contracts.Runs.Json;

namespace LouisAgent.Web.Evals.Public.Runs;

/// <summary>
/// Reads the run a site publishes with its own files, and the note beside it, with the run's own JSON options, strict
/// as every reader of a run. A site with no such file has none.
/// </summary>
/// <remarks>
/// A Gateway (Fowler) over the two files, so the public pages ask one reader and never join a path by hand. It reads
/// through the site's files, which the framework fills from the web root on the server and from the site's address in
/// the browser, so the page reads the same file wherever it is drawn. A file that is there but isn't a run is refused,
/// never half-read.
/// </remarks>
/// <param name="files">The site's own published files.</param>
/// <param name="eval">The eval whose run the site publishes.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0049-nothing-is-compatible-before-a-sale.md">ADR 0049: nothing is compatible before a sale</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0134-an-eval-is-one-file-of-conversations.md">ADR 0134: an eval is one file of conversations</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0120-nothing-is-hand-wired-from-the-framework.md">ADR 0120: nothing is hand-wired from the framework</seealso>
public sealed class PublishedRun(ISiteFiles files, string eval)
{
    /// <summary>The folder of the site's own files a run is published in.</summary>
    public const string Folder = "evals";

    /// <summary>The published run's file, by its path under the site's web root.</summary>
    public string RunPath => $"{Folder}/{eval}.json";

    /// <summary>The note's file, beside the run's.</summary>
    public string NotePath => $"{Folder}/{eval}.note.json";

    /// <summary>The run the site publishes and its note, or that it publishes none, or that it can't be read.</summary>
    public async Task<PublishedRunResult> ReadAsync()
    {
        // A site that fails when asked or takes too long, a file the site can't open, or a file that isn't a run, is
        // unreadable, never a site with none. A read the caller called off is the caller's, and comes through.
        try
        {
            if (await FindRunAsync() is not { } run) return PublishedRunResult.NonePublished;

            return PublishedRunResult.Of(run, await FindNoteAsync());
        }
        catch (HttpRequestException)
        {
            return PublishedRunResult.Unreadable;
        }
        catch (JsonException)
        {
            return PublishedRunResult.Unreadable;
        }
        catch (IOException)
        {
            return PublishedRunResult.Unreadable;
        }
        catch (UnauthorizedAccessException)
        {
            return PublishedRunResult.Unreadable;
        }
        catch (OperationCanceledException e) when (e.InnerException is TimeoutException)
        {
            return PublishedRunResult.Unreadable;
        }
    }

    /// <summary>The run the site publishes; none when it publishes none.</summary>
    public Task<EvalRun?> FindRunAsync() => FindAsync<EvalRun>(RunPath);

    /// <summary>The note beside the run: its commit and why it was picked; none when there is none.</summary>
    public Task<PublishedRunNote?> FindNoteAsync() => FindAsync<PublishedRunNote>(NotePath);

    /// <summary>One of the site's files, read strictly; none when the site doesn't have it.</summary>
    private async Task<T?> FindAsync<T>(string path) where T : class
    {
        await using var file = await files.OpenReadAsync(path);
        if (file is null) return null;

        return await JsonSerializer.DeserializeAsync<T>(file, RunJson.Options);
    }
}
