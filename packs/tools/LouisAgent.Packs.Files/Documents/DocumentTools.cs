using System.ComponentModel;
using System.Text;
using LouisAgent.Abstractions.Guardrails.Workspace;
using LouisAgent.Abstractions.Measures;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Messages.Holes.Files;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Audit;
using LouisAgent.Packs.Files.Documents.Messages;
using LouisAgent.Packs.Files.Documents.Messages.Holes.Tables;
using LouisAgent.Packs.Files.Documents.Messages.Holes.Text;

namespace LouisAgent.Packs.Files.Documents;

/// <summary>
/// Documents and spreadsheets in the workspace, one of the files toolset's five classes: their text in parts, a sheet
/// as a table.
/// </summary>
public sealed class DocumentTools
{
    /// <summary>The most a document may weigh to be read: 10 MB.</summary>
    private const int MaxDocumentBytes = 10 * 1024 * 1024;

    /// <summary>The fewest characters a document read returns at once.</summary>
    private const int FewestChars = 500;

    /// <summary>The most characters a document read returns at once.</summary>
    private const int MostChars = 30_000;

    /// <summary>The most rows a table read shows at once.</summary>
    private const int MostRows = 200;

    private readonly WorkspaceBoundary _boundary;

    /// <summary>The document tools for the workspace at this root, which no path may leave.</summary>
    public DocumentTools(string root)
    {
        _boundary = new WorkspaceBoundary(root);
    }

    /// <summary>
    /// Reads a PDF, a Word file or a spreadsheet as text, a part at a time, so a long one never floods the context.
    /// </summary>
    [Description(
        "Read the text of a PDF, Word document (.docx) or spreadsheet (.xlsx, .xls, .csv) in the workspace, with " +
        "page and sheet markers. Long documents come in parts: pass the startIndex the result gives to read on. Scanned " +
        "PDFs (images only) have no text. Use ReadWorkspaceFile for plain text files.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string ReadDocument(
        [Description("Workspace-relative file path.")] [ReadableInAudit]
        string relativePath,
        [Description("Maximum characters to return (default 12000, max 30000)")]
        int maxChars = 12_000,
        [Description("Character offset to continue from, as given in a previous result (default 0)")]
        int startIndex = 0)
    {
        string path = _boundary.Resolve(relativePath);
        if (SensitiveFiles.IsSensitive(path)) return MessageText.Format(ToolMessage.SensitiveRead);
        var missing = new FileNotFoundHoles(relativePath);
        if (!File.Exists(path)) return MessageText.Format(ToolMessage.FileNotFound, missing);

        string extension = Path.GetExtension(path);
        var unsupported = new DocumentTypeUnsupportedHoles(extension, string.Join(", ", DocumentText.Extensions));
        if (!DocumentText.CanRead(extension))
            return MessageText.Format(DocumentToolMessage.DocumentTypeUnsupported, unsupported);
        var tooLarge = new DocumentTooLargeHoles(new ByteSize(MaxDocumentBytes).Text);
        if (new FileInfo(path).Length > MaxDocumentBytes)
            return MessageText.Format(DocumentToolMessage.DocumentTooLarge, tooLarge);

        string text;
        try
        {
            using var file = File.OpenRead(path);
            text = DocumentText.Read(file, extension);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            var unreadable = new DocumentUnreadableHoles(relativePath, ex.Message);
            return MessageText.Format(ToolMessage.DocumentUnreadable, unreadable);
        }

        var noText = new DocumentNoTextHoles(relativePath);
        if (text.Length == 0) return MessageText.Format(DocumentToolMessage.DocumentNoText, noText);

        maxChars = Math.Clamp(maxChars, FewestChars, MostChars);
        startIndex = Math.Clamp(startIndex, 0, text.Length);
        int end = Math.Min(text.Length, startIndex + maxChars);
        var continues = new DocumentContinuesHoles(startIndex, end, text.Length);
        return text[startIndex..end] +
               (end < text.Length ? MessageText.Format(DocumentToolMessage.DocumentContinues, continues) : "");
    }

    /// <summary>
    /// Reads one sheet as a table, a page of rows at a time, and says how big it is and which sheets there are.
    /// </summary>
    [Description(
        "Read a spreadsheet (.xlsx, .xls) or CSV as a table: one sheet's rows, the first as the header, a page at a " +
        "time. Says how many rows and columns there are and which sheets exist. For counting or calculating over the rows, " +
        "use it to see the shape, then a script.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string ReadTable(
        [Description("Workspace-relative file path.")] [ReadableInAudit]
        string relativePath,
        [Description("The sheet's name (default: the first sheet)")]
        string sheet = "",
        [Description("First data row to show, after the header (default 0)")]
        int startRow = 0,
        [Description("Rows to show (1-200, default 50)")]
        int maxRows = 50)
    {
        string path = _boundary.Resolve(relativePath);
        if (SensitiveFiles.IsSensitive(path)) return MessageText.Format(ToolMessage.SensitiveRead);
        var missing = new FileNotFoundHoles(relativePath);
        if (!File.Exists(path)) return MessageText.Format(ToolMessage.FileNotFound, missing);
        string extension = Path.GetExtension(path);
        var unsupported = new TableTypeUnsupportedHoles(extension, string.Join(", ", DocumentText.TableExtensions));
        if (!DocumentText.TableExtensions.Contains(extension.ToLowerInvariant()))
            return MessageText.Format(DocumentToolMessage.TableTypeUnsupported, unsupported);
        var tooLarge = new DocumentTooLargeHoles(new ByteSize(MaxDocumentBytes).Text);
        if (new FileInfo(path).Length > MaxDocumentBytes)
            return MessageText.Format(DocumentToolMessage.DocumentTooLarge, tooLarge);

        (IReadOnlyList<string> Sheets, string Sheet, List<string[]>? Rows) table;
        try
        {
            using var file = File.OpenRead(path);
            table = DocumentText.Table(file, extension, sheet);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            var unreadable = new DocumentUnreadableHoles(relativePath, ex.Message);
            return MessageText.Format(ToolMessage.DocumentUnreadable, unreadable);
        }

        string sheets = string.Join(", ", table.Sheets);
        var unknown = new TableSheetUnknownHoles(sheet, sheets);
        if (table.Rows is null) return MessageText.Format(DocumentToolMessage.TableSheetUnknown, unknown);
        var empty = new TableEmptyHoles(table.Sheet);
        if (table.Rows.Count == 0) return MessageText.Format(DocumentToolMessage.TableEmpty, empty);

        string[] header = table.Rows[0];
        var data = table.Rows.Skip(1).ToList();
        int columns = table.Rows.Max(r => r.Length);
        startRow = Math.Clamp(startRow, 0, Math.Max(0, data.Count - 1));
        var shown = data.Skip(startRow).Take(Math.Clamp(maxRows, 1, MostRows)).ToList();

        // The table's size and the rows this page shows, then the rows, then where the next page starts.
        var page = new TableShownHoles(table.Sheet, sheets, data.Count, columns,
            shown.Count == 0 ? 0 : startRow + 1, startRow + shown.Count);
        var text = new StringBuilder();
        text.AppendLine(MessageText.Format(DocumentToolMessage.TableShown, page));
        text.Append(MarkdownTable.Render(header, shown, columns));
        var next = new TableContinuesHoles(startRow + shown.Count);
        if (startRow + shown.Count < data.Count)
            text.Append(MessageText.Format(DocumentToolMessage.TableContinues, next));
        return ProcessRunner.Truncate(text.ToString().TrimEnd());
    }
}
