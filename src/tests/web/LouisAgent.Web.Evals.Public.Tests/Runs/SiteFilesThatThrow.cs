using LouisAgent.Api.Contracts.Site;

namespace LouisAgent.Web.Evals.Public.Tests.Runs;

/// <summary>A site's files that fail with the exception given on every file asked for, as a real reader can.</summary>
internal sealed class SiteFilesThatThrow(Exception failure) : ISiteFiles
{
    /// <inheritdoc />
    public Task<Stream?> OpenReadAsync(string path) => Task.FromException<Stream?>(failure);
}
