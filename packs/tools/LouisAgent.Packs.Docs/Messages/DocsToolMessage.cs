using LouisAgent.Packs.Docs.Messages.Holes.Paths;
using LouisAgent.Packs.Docs.Messages.Holes.Search;
using System.ComponentModel;
using LouisAgent.Abstractions.Messages;

namespace LouisAgent.Packs.Docs.Messages;

/// <summary>The docs pack's texts the model reads (ADR 0009), pinned by <c>DocsToolMessageSnapshot.json</c>.</summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0009-message-text-as-enum-templates.md">ADR 0009: message text as enum templates</seealso>
public enum DocsToolMessage
{
    [Description("There is no doc at '{Path}'. ListDocs shows what is there.")]
    [Holes(typeof(DocNotFoundHoles))]
    DocNotFound,

    [Description("There is no folder '{Path}' in the docs. ListDocs with no folder shows the top.")]
    [Holes(typeof(FolderNotFoundHoles))]
    FolderNotFound,

    [Description("'{Path}' is outside the docs: only a path under the docs root, with no '..', can be read.")]
    [Holes(typeof(OutsideTheDocsHoles))]
    OutsideTheDocs,

    [Description("'{Path}' is not a doc: only .md and .txt files are read here.")]
    [Holes(typeof(NotADocHoles))]
    NotADoc,

    [Description("'{Path}' is over {Max}; a doc that size is not read whole. Search it instead.")]
    [Holes(typeof(DocTooLargeHoles))]
    DocTooLarge,

    [Description("SearchDocs needs some text to look for.")]
    QueryEmpty,

    [Description("Nothing in the docs contains '{Query}'. Try another word, or ListDocs to see what is there.")]
    [Holes(typeof(NothingFoundHoles))]
    NothingFound,

    [Description("'{Path}' is empty.")]
    [Holes(typeof(FolderEmptyHoles))]
    FolderEmpty,
}
