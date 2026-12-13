using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.DocDiagrams.Messages.Holes;

namespace LouisAgent.DocDiagrams.Messages;

/// <summary>What the docs' diagram tool says (ADR 0009: a text is a member of a message enum).</summary>
public enum DocDiagramsUserText
{
    [Holes(typeof(PathHoles))]
    [Description("{Path} written.")]
    Written,

    [Holes(typeof(PathHoles))]
    [Description("{Path} is not what its JSON draws: run the tool and commit what it writes.")]
    Stale,

    [Holes(typeof(UnreadableHoles))]
    [Description("{Path} can't be drawn: {Reason}")]
    Unreadable,

    [Holes(typeof(SummaryHoles))]
    [Description("{Written} written, {Unchanged} unchanged, {Stale} stale, {Failed} that can't be drawn.")]
    Summary,

    [Holes(typeof(UnreadMermaidHoles))]
    [Description("This Mermaid line can't be read: {Line}")]
    UnreadMermaid,

    [Holes(typeof(ImportedHoles))]
    [Description("{Path} written from lines {Start} to {End} of {Doc}. Put this in their place: {Link}")]
    Imported,

    [Description("--docs needs a folder after it.")]
    DocsNeedsFolder,

    [Holes(typeof(DocsFolderMissingHoles))]
    [Description("The folder {Path} given to --docs does not exist.")]
    DocsFolderMissing
}
