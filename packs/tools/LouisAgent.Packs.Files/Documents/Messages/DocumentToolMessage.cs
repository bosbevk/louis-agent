using LouisAgent.Packs.Files.Documents.Messages.Holes.Tables;
using LouisAgent.Packs.Files.Documents.Messages.Holes.Text;
using System.ComponentModel;
using LouisAgent.Abstractions.Messages;

namespace LouisAgent.Packs.Files.Documents.Messages;

/// <summary>
/// What the document tools tell the model, about tables and documents: what went wrong and what to do instead. Each
/// member is named for what happened, its <c>[Description]</c> is the text, and its named holes are the record it
/// names, filled by <c>MessageText.Format</c>.
/// </summary>
public enum DocumentToolMessage
{
    [Description("ReadTable reads {Supported}; '{Extension}' isn't one of them.")]
    [Holes(typeof(TableTypeUnsupportedHoles))]
    TableTypeUnsupported,

    [Description("No sheet named '{Sheet}'. Sheets: {Sheets}.")]
    [Holes(typeof(TableSheetUnknownHoles))]
    TableSheetUnknown,

    [Description("Sheet '{Sheet}' is empty.")]
    [Holes(typeof(TableEmptyHoles))]
    TableEmpty,

    [Description(
        """
        Sheet '{Sheet}' (sheets: {Sheets}): {Rows} rows × {Columns} columns; rows {First}-{Last} below, the first row as the header.
        """)]
    [Holes(typeof(TableShownHoles))]
    TableShown,

    [Description("\n[More rows: call ReadTable with startRow={Next} to continue.]")]
    [Holes(typeof(TableContinuesHoles))]
    TableContinues,

    [Description(
        "ReadDocument reads {Supported}; '{Extension}' isn't one of them. Use ReadWorkspaceFile for text files.")]
    [Holes(typeof(DocumentTypeUnsupportedHoles))]
    DocumentTypeUnsupported,

    [Description("{Path} has no text to read: a scanned PDF holds only images, and this tool has no OCR.")]
    [Holes(typeof(DocumentNoTextHoles))]
    DocumentNoText,

    [Description("Document is larger than the {Max} reading limit.")]
    [Holes(typeof(DocumentTooLargeHoles))]
    DocumentTooLarge,

    [Description(
        "\n[Showing characters {Start}-{End} of {Length}. Call ReadDocument with startIndex={End} to continue.]")]
    [Holes(typeof(DocumentContinuesHoles))]
    DocumentContinues,
}
