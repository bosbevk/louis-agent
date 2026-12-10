using System.Text;
using LouisAgent.Api.Contracts.Site;

namespace LouisAgent.Web.Evals.Public.Tests.Runs;

/// <summary>A site's own files held in memory by path, which records every path it is asked for.</summary>
internal sealed class SiteFilesFake(IReadOnlyDictionary<string, string> files) : ISiteFiles
{
    /// <summary>Every path asked for, in order.</summary>
    public List<string> Asked { get; } = [];

    /// <inheritdoc />
    public Task<Stream?> OpenReadAsync(string path)
    {
        Asked.Add(path);
        if (!files.TryGetValue(path, out string? text)) return Task.FromResult<Stream?>(null);

        return Task.FromResult<Stream?>(new MemoryStream(Encoding.UTF8.GetBytes(text)));
    }
}
