namespace LouisAgent.Api.Contracts.Site;

/// <summary>
/// The site's own published files, read by path: from the web root when a page is drawn on the server, and from the
/// site's own address in the browser.
/// </summary>
/// <remarks>
/// A Separated Interface (Fowler) with a Strategy behind it: the web reads a file through it and the host fills it,
/// and neither references the other, so a page reads the same file wherever it is drawn and no site wires it.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0120-nothing-is-hand-wired-from-the-framework.md">ADR 0120: nothing is hand-wired from the framework</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0109-a-page-is-served-as-html.md">ADR 0109: a page is served as HTML</seealso>
public interface ISiteFiles
{
    /// <summary>
    /// The file at this path under the site's web root, to read; none when the site has no such file. The path is the
    /// file's own name, never an escaped address.
    /// </summary>
    Task<Stream?> OpenReadAsync(string path);
}
