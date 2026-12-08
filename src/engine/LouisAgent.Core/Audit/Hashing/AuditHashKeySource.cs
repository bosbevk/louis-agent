using LouisAgent.Choices;

namespace LouisAgent.Core.Audit.Hashing;

/// <summary>Where the key a host's audit hashes under came from: its settings, or made for this process.</summary>
public enum AuditHashKeySource
{
    /// <summary>The host set <c>Agent:AuditHashKey</c>.</summary>
    [WireName("configured")] Configured,

    /// <summary>Made when the process started, kept only in its memory, and gone when it ends.</summary>
    [WireName("made for this process")] MadeForProcess
}
