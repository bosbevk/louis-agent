using LouisAgent.Packs.DotNet.Messages.Holes;
using System.ComponentModel;
using LouisAgent.Abstractions.Messages;

namespace LouisAgent.Packs.DotNet.Messages;

/// <summary>
/// What the .NET toolset tells the model: what went wrong and what to do instead. Each member is named for what
/// happened, its <c>[Description]</c> is the text, and its named holes are the record it names, filled by
/// <c>MessageText.Format</c>.
/// </summary>
public enum DotNetToolMessage
{
    [Description("Error: specify the project to run (see DotNetListProjects).")]
    DotNetProjectRequired,

    [Description("Error: filter must be '', 'outdated' or 'vulnerable'.")]
    DotNetPackageFilterInvalid,

    [Description("Error: '{Project}' not found. Use DotNetListProjects to see available projects.")]
    [Holes(typeof(DotNetProjectNotFoundHoles))]
    DotNetProjectNotFound,

    [Description("No .NET solutions or projects found.")]
    NoDotNetProjects,

    [Description("Timed out.\n{Output}")]
    [Holes(typeof(TimedOutWithOutputHoles))]
    TimedOutWithOutput,

    [Description("Succeeded.")] BuildSucceeded,

    [Description("FAILED (exit code {ExitCode}).")]
    [Holes(typeof(BuildFailedHoles))]
    BuildFailed,

    [Description("... {Count} more warning(s)")]
    [Holes(typeof(MoreWarningsHoles))]
    MoreWarnings,

    [Description("Test run timed out.\n{Output}")]
    [Holes(typeof(TestRunTimedOutHoles))]
    TestRunTimedOut,

    [Description("... more failures omitted")]
    MoreFailures,

    [Description("Tests passed.")] TestsPassed,

    [Description("Build failed before tests ran.\n{Build}")]
    [Holes(typeof(BuildFailedBeforeTestsHoles))]
    BuildFailedBeforeTests,
}
