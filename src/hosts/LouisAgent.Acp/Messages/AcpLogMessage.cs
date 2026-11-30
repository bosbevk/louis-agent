using System.ComponentModel;
using LouisAgent.Acp.Messages.Holes.Log.Failures;
using LouisAgent.Acp.Messages.Holes.Log.Repository;
using LouisAgent.Acp.Messages.Holes.Log.Turns;
using LouisAgent.Composition.Messages;

namespace LouisAgent.Acp.Messages;

/// <summary>
/// The ACP server's log lines ([ACP] …): written to stderr, never stdout, which carries the protocol.
/// </summary>
/// <remarks>Each line's holes are a record named for what they hold, shared by the lines that hold the same.</remarks>
public enum AcpLogMessage
{
    [Description("Resource link path extracted: {Path}")]
    [Holes(typeof(ActiveFileHoles))]
    ResourceLinkPath,

    [Description("Searching for git root from: {Path}")]
    [Holes(typeof(ActiveFileHoles))]
    SearchingGitRoot,

    [Description("FindGitRoot returned: {Root}")]
    [Holes(typeof(GitRootHoles))]
    FindGitRootReturned,

    [Description("✓ Detected git root from resource_link: {Root}")]
    [Holes(typeof(GitRootHoles))]
    GitRootDetected,

    [Description("✓ Set AGENT_WORKING_DIRECTORY to: {Root}")]
    [Holes(typeof(GitRootHoles))]
    WorkingDirectorySet,

    [Description("✗ No git root found for: {Path}")]
    [Holes(typeof(ActiveFileHoles))]
    NoGitRoot,

    [Description("✗ No resource_link found in parameters")]
    NoResourceLink,

    [Description("Raw parameters:\n{Parameters}\n")]
    [Holes(typeof(RawParametersHoles))]
    RawParameters,

    [Description("Prompt: {Chars} chars: {Prompt}")]
    [Holes(typeof(PromptReceivedHoles))]
    PromptReceived,

    [Description("Usage: {Line}")]
    [Holes(typeof(UsageLineHoles))]
    UsageLine,

    [Description("Agent operation cancelled: {Reason}")]
    [Holes(typeof(CancelledHoles))]
    OperationCancelled,

    [Description("Inner exception: {ErrorType}: {Reason}")]
    [Holes(typeof(FailureHoles))]
    InnerException,

    [Description("Stack trace: {Trace}")]
    [Holes(typeof(StackTraceHoles))]
    StackTrace,

    [Description("Unexpected error in PromptAsync: {ErrorType}: {Reason}")]
    [Holes(typeof(FailureHoles))]
    PromptFailed,

    [Description("Embedded resource {Uri}: {Chars} chars")]
    EmbeddedResource,

    [Description("Attached file not found in the container: {Uri}")]
    AttachedFileMissing,

    [Description("Attached file {Name} read from {Path}: {Chars} chars")]
    AttachedFileRead,

    [Description("Error reading attached file {Path}: {Reason}")]
    AttachedFileReadFailed,

    [Description("FindGitRoot: normalized path = {Path}")]
    FindGitRootNormalized,

    [Description("Trying direct path...")]
    TryingDirectPath,

    [Description("  ✓ Found .git (direct path): {Path}")]
    FoundGitDirect,

    [Description("  - No .git at: {Path}")]
    NoGitAt,

    [Description("Direct path search exhausted. Generating container path candidates...")]
    DirectPathExhausted,

    [Description("Generated {Count} container path candidates")]
    CandidatesGenerated,

    [Description("Trying container path: {Path}")]
    TryingContainerPath,

    [Description("  Depth {Depth}: checking {Path}")]
    CheckingDepth,

    [Description("  ✓ Found .git (mapped path): {Path}")]
    FoundGitMapped,

    [Description("✗ No .git found in any candidate paths")]
    NoGitFound,

    [Description("Added candidate from ACP_MOUNT_MAPPINGS: {Path}")]
    CandidateFromMappings,

    [Description("Found matching file in {Root}: {File}")]
    MatchingFile,

    [Description("Request failed")]
    RequestFailed,

    [Description("The ACP server stopped")]
    ServerStopped,
}
