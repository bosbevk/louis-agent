using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Web.Docs.Messages.Holes;

namespace LouisAgent.Web.Docs.Messages;

/// <summary>What the docs' parts say when a site is set up wrong.</summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0009-message-text-as-enum-templates.md">ADR 0009: message text as enum templates</seealso>
public enum DocsErrorMessage
{
    [Description(
        """
        A page links to a doc, but the site names no docs' address. Add .Docs(DocsAddress.GitHub(repository, branch)) to its areas, or .Docs(new DocsAddress(site)) once the docs have a site of their own.
        """)]
    NoDocsAddress,

    [Description(
        """
        The contents hold no page at '{Address}', so '{Title}' can't go after it. Name the address of a page in the contents, as its menu lists it.
        """)]
    [Holes(typeof(PageAfterNoPageHoles))]
    PageAfterNoPage
}
