namespace LouisAgent.Core.Audit.Records.Attribution;

/// <summary>
/// What let a call run: the host's named policy, an engine with no policy, a person's answer, an approval remembered
/// from an earlier answer, or nothing at all, when the call came from outside any turn.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
public enum AuthorityKind
{
    /// <summary>The host's policy let it run, without asking anyone.</summary>
    Policy,

    /// <summary>The engine was built with no policy, so nothing stood in its way.</summary>
    NoPolicy,

    /// <summary>
    /// A person's answer to the request for approval decided it: on a call's line it let the call run, and on the
    /// answer's own line it is what they answered.
    /// </summary>
    Answer,

    /// <summary>
    /// An approval for the rest of the chat a person gave earlier, for this same call, by its first request: on a
    /// call's line it let the call run, and on the remembered line it is what answered the call again.
    /// </summary>
    Remembered,

    /// <summary>No tool loop stood in front of it, as on the MCP server's route; a record is not an approval.</summary>
    Ungated,
}
