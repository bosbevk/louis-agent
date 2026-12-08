namespace LouisAgent.Core.Audit.Platform;

/// <summary>The family of operating system a writer of the audit record ran on, as its claim names it.</summary>
public enum OsFamily
{
    /// <summary>Linux, where a supported file system's flush is documented to reach the disk.</summary>
    Linux,

    /// <summary>Windows.</summary>
    Windows,

    /// <summary>macOS.</summary>
    Mac,

    /// <summary>Any other system .NET runs on.</summary>
    Other,
}
