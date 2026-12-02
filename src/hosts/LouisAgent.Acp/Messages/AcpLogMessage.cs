using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Acp.Messages.Holes.Log.Attachments;
using LouisAgent.Acp.Messages.Holes.Log.Failures;
using LouisAgent.Acp.Messages.Holes.Log.GitRoots.Direct;
using LouisAgent.Acp.Messages.Holes.Log.GitRoots.Mapped;
using LouisAgent.Acp.Messages.Holes.Log.Paths;
using LouisAgent.Acp.Messages.Holes.Log.Repository;
using LouisAgent.Acp.Messages.Holes.Log.Turns;

namespace LouisAgent.Acp.Messages;

/// <summary>
/// The ACP server's log lines ([ACP] …): written to stderr, never stdout, which carries the protocol.
/// </summary>
/// <remarks>Each line's holes are a record named for it, in <c>Holes/Log/</c> by what the line is about.</remarks>
public enum AcpLogMessage
{
    [Description("Resource link path extracted: {Path}")]
    [Holes(typeof(ResourceLinkPathHoles))]
    ResourceLinkPath,

    [Description("Searching for git root from: {Path}")]
    [Holes(typeof(SearchingGitRootHoles))]
    SearchingGitRoot,

    [Description("FindGitRoot returned: {Root}")]
    [Holes(typeof(FindGitRootReturnedHoles))]
    FindGitRootReturned,

    [Description("✓ Detected git root from resource_link: {Root}")]
    [Holes(typeof(GitRootDetectedHoles))]
    GitRootDetected,

    [Description("✓ Set AGENT_WORKING_DIRECTORY to: {Root}")]
    [Holes(typeof(WorkingDirectorySetHoles))]
    WorkingDirectorySet,

    [Description("✗ No git root found for: {Path}")]
    [Holes(typeof(NoGitRootHoles))]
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
    [Holes(typeof(OperationCancelledHoles))]
    OperationCancelled,

    [Description("Inner exception: {ErrorType}: {Reason}")]
    [Holes(typeof(InnerExceptionHoles))]
    InnerException,

    [Description("Stack trace: {Trace}")]
    [Holes(typeof(StackTraceHoles))]
    StackTrace,

    [Description("Unexpected error in PromptAsync: {ErrorType}: {Reason}")]
    [Holes(typeof(PromptFailedHoles))]
    PromptFailed,

    [Description("Embedded resource {Uri}: {Chars} chars")]
    [Holes(typeof(EmbeddedResourceHoles))]
    EmbeddedResource,

    [Description("Attached file not found in the container: {Uri}")]
    [Holes(typeof(AttachedFileMissingHoles))]
    AttachedFileMissing,

    [Description("Attached file {Name} read from {Path}: {Chars} chars")]
    [Holes(typeof(AttachedFileReadHoles))]
    AttachedFileRead,

    [Description("Error reading attached file {Path}: {Reason}")]
    [Holes(typeof(AttachedFileReadFailedHoles))]
    AttachedFileReadFailed,

    [Description("FindGitRoot: normalized path = {Path}")]
    [Holes(typeof(FindGitRootNormalizedHoles))]
    FindGitRootNormalized,

    [Description("Trying direct path...")]
    TryingDirectPath,

    [Description("  ✓ Found .git (direct path): {Path}")]
    [Holes(typeof(FoundGitDirectHoles))]
    FoundGitDirect,

    [Description("  - No .git at: {Path}")]
    [Holes(typeof(NoGitAtHoles))]
    NoGitAt,

    [Description("Direct path search exhausted. Generating container path candidates...")]
    DirectPathExhausted,

    [Description("Generated {Count} container path candidates")]
    [Holes(typeof(CandidatesGeneratedHoles))]
    CandidatesGenerated,

    [Description("Trying container path: {Path}")]
    [Holes(typeof(TryingContainerPathHoles))]
    TryingContainerPath,

    [Description("  Depth {Depth}: checking {Path}")]
    [Holes(typeof(CheckingDepthHoles))]
    CheckingDepth,

    [Description("  ✓ Found .git (mapped path): {Path}")]
    [Holes(typeof(FoundGitMappedHoles))]
    FoundGitMapped,

    [Description("✗ No .git found in any candidate paths")]
    NoGitFound,

    [Description("Added candidate from Acp:MountMappings: {Path}")]
    [Holes(typeof(CandidateFromMappingsHoles))]
    CandidateFromMappings,

    [Description("Found matching file in {Root}: {File}")]
    [Holes(typeof(MatchingFileHoles))]
    MatchingFile,

    [Description("Request failed")]
    RequestFailed,

    [Description("The ACP server stopped")]
    ServerStopped,
}
