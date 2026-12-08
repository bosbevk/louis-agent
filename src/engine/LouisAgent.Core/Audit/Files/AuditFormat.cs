namespace LouisAgent.Core.Audit.Files;

/// <summary>
/// The shape of the lines this build writes and reads, and the folder they are kept in inside the audit folder. A
/// later shape gets a folder of its own, so lines of two shapes never share a chain.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0049-nothing-is-compatible-before-a-sale.md">ADR 0049: nothing is backward compatible before a sale</seealso>
public static class AuditFormat
{
    /// <summary>The format's folder's name, inside the audit folder.</summary>
    public const string Folder = "format-2";

    /// <summary>The format's folder inside an audit folder, in its one spelling.</summary>
    public static string FolderIn(string audit) => Path.Combine(AuditFolder.FullPath(audit), Folder);
}
