using System.Net;
using LouisAgent.Api.Contracts.Site;

namespace LouisAgent.Web.Evals.Public.Runs;

/// <summary>The site's own files, asked for at the site's own address, for a page drawn in the browser.</summary>
/// <remarks>
/// A site that can't be reached throws, since a page must not say a file is missing when it only failed to ask.
/// </remarks>
/// <param name="http">The site's client, on its own address; none, or one with no address, asks nothing.</param>
public sealed class SiteFilesOverHttp(HttpClient? http) : ISiteFiles
{
    /// <inheritdoc />
    public async Task<Stream?> OpenReadAsync(string path)
    {
        // A client with no address has nowhere to ask.
        if (http?.BaseAddress is null) return null;

        // The path is the file's own name under the web root, so each of its parts is escaped into the address.
        string address = string.Join('/', path.Split('/').Select(Uri.EscapeDataString));
        using var answer = await http.GetAsync(address);
        if (answer.StatusCode == HttpStatusCode.NotFound) return null;

        answer.EnsureSuccessStatusCode();
        // The file is copied out, so the caller owns what it reads and the answer can be let go here.
        var file = new MemoryStream();
        await answer.Content.CopyToAsync(file);
        file.Position = 0;
        return file;
    }
}
