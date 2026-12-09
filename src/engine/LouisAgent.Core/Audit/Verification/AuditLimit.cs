namespace LouisAgent.Core.Audit.Verification;

/// <summary>What a verdict on the audit record can't prove, however whole the chain is.</summary>
public enum AuditLimit
{
    /// <summary>
    /// The tail is all there: lines cut off the end, or a newer month's file gone whole, leave a chain that holds.
    /// </summary>
    TailNotProved,

    /// <summary>
    /// How durable a line was when written is only what its writer asserted when it opened the folder, never proved;
    /// a folder may have been copied or moved since, so the file system it is on today is no evidence of it.
    /// </summary>
    DurabilityIsTheWriters,

    /// <summary>
    /// Lines of an earlier format, at the audit folder's top, are not examined: the verdict is on this format's
    /// lines only, even when every one of them verifies.
    /// </summary>
    EarlierFormatsNotRead,

    /// <summary>The retained chain begins at a local anchor. Earlier records were not verified.</summary>
    RetainedHeadNotProved,
}
