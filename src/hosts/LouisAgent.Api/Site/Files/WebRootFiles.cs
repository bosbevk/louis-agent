using LouisAgent.Api.Contracts.Site;
using Microsoft.Extensions.FileProviders;

namespace LouisAgent.Api.Site.Files;

/// <summary>The site's own files, read from its web root, for a page drawn on the server.</summary>
/// <param name="webRoot">The host's web root, where the site's published files are.</param>
public sealed class WebRootFiles(IFileProvider webRoot) : ISiteFiles
{
    /// <inheritdoc />
    public Task<Stream?> OpenReadAsync(string path)
    {
        var file = webRoot.GetFileInfo(path);
        return Task.FromResult(file.Exists ? file.CreateReadStream() : null);
    }
}
