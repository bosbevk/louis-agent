using System.ComponentModel;
using System.Text;
using System.Text.RegularExpressions;
using LouisAgent.Abstractions.Guardrails.Workspace;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Messages.Holes.Processes;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Audit;
using LouisAgent.Abstractions.Tools.Listing;
using LouisAgent.Packs.DotNet.Messages;
using LouisAgent.Packs.DotNet.Messages.Holes;

namespace LouisAgent.Packs.DotNet;

/// <summary>
/// .NET SDK toolset: build, test, run and inspect projects inside the workspace.
/// Output is condensed (diagnostics, failed tests, stack traces) so the model sees what matters, not MSBuild noise.
/// </summary>
public sealed class DotNetTools
{
    /// <summary>The most a result holds, so a long build log can't flood the context.</summary>
    private const int MaxOutputChars = 12_000;

    /// <summary>The most compile errors a build's summary lists.</summary>
    private const int MostErrorsShown = 50;

    /// <summary>The most warnings a build's summary lists, when it lists them.</summary>
    private const int MostWarningsShown = 30;

    /// <summary>How long a build, a restore or a clean may run.</summary>
    private static readonly TimeSpan BuildTimeout = TimeSpan.FromMinutes(5);

    /// <summary>How long a test run may take.</summary>
    private static readonly TimeSpan TestTimeout = TimeSpan.FromMinutes(10);

    /// <summary>How long listing the SDKs or the runtimes may take.</summary>
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(30);

    /// <summary>How long listing a project's packages, or adding one, may take.</summary>
    private static readonly TimeSpan PackageTimeout = TimeSpan.FromMinutes(2);

    /// <summary>How long taking a package out may take.</summary>
    private static readonly TimeSpan RemoveTimeout = TimeSpan.FromMinutes(1);

    /// <summary>
    /// The folders the project listing skips, the build output its description names; a folder named packages may hold
    /// source, so it is listed.
    /// </summary>
    private static readonly HashSet<string> BuildOutput = new(StringComparer.OrdinalIgnoreCase)
    {
        "bin",
        "obj",
        "node_modules",
        ".git"
    };

    /// <summary>The most failed tests a test run's summary lists.</summary>
    private const int MostFailuresShown = 20;

    /// <summary>The longest a program run may be given, in seconds.</summary>
    private const int MostSeconds = 600;

    /// <summary>
    /// One compiler error or warning line, its text and its kind, as in
    /// <c>C:\src\Foo.cs(12,5): error CS1002: ; expected [C:\src\Foo.csproj]</c>.
    /// </summary>
    private static readonly Regex DiagnosticLine = new(
        @"^(?<text>.*?:\s*(?<kind>error|warning)\s+(?<code>[A-Za-z]+\d+)\s*:.*?)(?:\s+\[[^\]]+\])?\s*$",
        RegexOptions.Compiled | RegexOptions.Multiline);

    /// <summary>The workspace the tools work in, unless ACP set another folder.</summary>
    private readonly string _workspaceRoot;

    /// <summary>The user every dotnet command runs as.</summary>
    private readonly ChildAccount _account;

    /// <summary>The .NET tools for the workspace at this root, run as this account's user.</summary>
    public DotNetTools(string workspaceRoot, ChildAccount account)
    {
        _workspaceRoot = Path.GetFullPath(workspaceRoot);
        _account = account;
    }

    /// <summary>Every solution and project file in the workspace, solutions first.</summary>
    [Description(
        """
        Lists every .sln/.slnx solution and .csproj/.fsproj project file found anywhere in the workspace, excluding build output directories (bin, obj, node_modules, .git). Solutions are listed before projects, both sorted alphabetically. Use this first to discover a valid target path before calling DotNetBuild, DotNetTest or DotNetRun -- it does not inspect project contents or installed SDKs, only locate files.
        """)]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string DotNetListProjects()
    {
        string root = WorkingDirectory;
        // The workspace's walk never goes through a link, so the list stays inside it.
        var files = WorkspaceWalk.EnumerateFiles(root, BuildOutput)
            .Where(f => f.EndsWith(".sln") || f.EndsWith(".slnx") || f.EndsWith(".csproj") || f.EndsWith(".fsproj"))
            .Select(f => Path.GetRelativePath(root, f))
            .OrderBy(f => f.EndsWith(".sln") || f.EndsWith(".slnx") ? 0 : 1)
            .ThenBy(f => f)
            .ToList();
        return files.Count == 0 ? MessageText.Format(DotNetToolMessage.NoDotNetProjects) : string.Join('\n', files);
    }

    /// <summary>The .NET SDKs and runtimes on this machine.</summary>
    [Description(
        """
        Reports the .NET SDKs and runtimes installed on the machine running the agent, via `dotnet --list-sdks` and `dotnet --list-runtimes`. Use this to check whether a specific SDK or runtime version is available before a build fails with a version-mismatch error, or when asked what .NET version is installed. It reports nothing about the workspace's own projects -- use DotNetListProjects for that.
        """)]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string DotNetSdkInfo()
    {
        var sdks = RunDotNet(["--list-sdks"], ProbeTimeout);
        var runtimes = RunDotNet(["--list-runtimes"], ProbeTimeout);
        return $"SDKs:\n{sdks.Output.Trim()}\n\nRuntimes:\n{runtimes.Output.Trim()}";
    }

    /// <summary>Builds a solution, a project or a folder, and says in short whether it passed and why not.</summary>
    [Description(
        """
        Builds a .NET solution, project or folder (or the whole workspace root if `project` is empty) with `dotnet build`, and returns a condensed summary of errors and warnings in `file(line,col): code: message` form, with raw MSBuild noise filtered out. Only the first 50 errors and 30 warnings are included; set `includeWarnings` to false to see errors only. Times out after 5 minutes. Use this to check whether code compiles -- it does not run tests (use DotNetTest) or execute the program (use DotNetRun, which builds internally anyway).
        """)]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string DotNetBuild(
        [Description("Relative path to a .sln/.csproj or folder; empty = workspace root")] [ReadableInAudit]
        string project = "",
        [Description("Build configuration, e.g. Debug or Release")] [ReadableInAudit]
        string configuration = "Debug",
        [Description("If true, include warnings in the summary (errors are always included)")] [ReadableInAudit]
        bool includeWarnings = true,
        CancellationToken cancellationToken = default)
    {
        if (!TryResolveTarget(project, out var target, out var error)) return error;

        var result =
            RunDotNet(
                ["build", .. target, "-c", configuration, "-nologo", "-nodeReuse:false", "-v:q", "-clp:NoSummary"],
                BuildTimeout, cancellationToken: cancellationToken);
        return SummarizeBuild(result, includeWarnings);
    }

    /// <summary>Restores a project's packages from their feeds.</summary>
    [Description(
        """
        Restores NuGet package dependencies for a solution, project or folder via `dotnet restore`, returning the same condensed error/warning summary as DotNetBuild. Needed before a build or test run only when packages have changed or a restore error is suspected -- DotNetBuild and DotNetTest already restore implicitly as part of the build. Times out after 5 minutes.
        """)]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string DotNetRestore(
        [Description("Relative path to a .sln/.csproj or folder; empty = workspace root")] [ReadableInAudit]
        string project = "",
        CancellationToken cancellationToken = default)
    {
        if (!TryResolveTarget(project, out var target, out var error)) return error;
        var result = RunDotNet(["restore", .. target, "-nologo", "-v:q"], BuildTimeout,
            cancellationToken: cancellationToken);
        return SummarizeBuild(result, includeWarnings: true);
    }

    /// <summary>Removes a project's build output.</summary>
    [Description(
        """
        Removes build output (bin/obj) for a solution, project or folder via `dotnet clean`, returning a condensed summary with warnings always omitted. Use this to force a full rebuild when stale build artifacts are suspected of causing incorrect behavior -- it does not rebuild afterward, so follow it with DotNetBuild if fresh output is needed. Times out after 5 minutes.
        """)]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string DotNetClean(
        [Description("Relative path to a .sln/.csproj or folder; empty = workspace root")] [ReadableInAudit]
        string project = "",
        [Description("Build configuration, e.g. Debug or Release")] [ReadableInAudit]
        string configuration = "Debug",
        CancellationToken cancellationToken = default)
    {
        if (!TryResolveTarget(project, out var target, out var error)) return error;
        var result = RunDotNet(["clean", .. target, "-c", configuration, "-nologo", "-v:q"], BuildTimeout,
            cancellationToken: cancellationToken);
        return SummarizeBuild(result, includeWarnings: false);
    }

    /// <summary>Runs the tests, filtered when asked, and says in short what passed and what failed.</summary>
    [Description(
        """
        Runs the test suite for a solution, test project or folder via `dotnet test`, building first unless `noBuild` is true, and returns the pass/fail summary plus the failure message and stack trace for each failed test (up to 20). If compilation fails before any test runs, the build-error summary is returned instead of a test summary. Use `filter` to scope to specific tests (e.g. `FullyQualifiedName~ParserTests`) rather than running the whole suite. Times out after 10 minutes -- a hanging test is killed and reported as a timeout rather than left to run indefinitely.
        """)]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string DotNetTest(
        [Description("Relative path to a .sln/test .csproj or folder; empty = workspace root")] [ReadableInAudit]
        string project = "",
        [Description("Optional test filter, e.g. 'FullyQualifiedName~ParserTests' or 'Name=MyTest'")]
        string filter = "",
        [Description("Build configuration, e.g. Debug or Release")] [ReadableInAudit]
        string configuration = "Debug",
        [Description("If true, skip the build step (use after a successful Build)")] [ReadableInAudit]
        bool noBuild = false,
        CancellationToken cancellationToken = default)
    {
        if (!TryResolveTarget(project, out var target, out var error)) return error;

        List<string> args = ["test", .. target, "-c", configuration, "--nologo", "-nodeReuse:false"];
        if (!string.IsNullOrWhiteSpace(filter)) args.AddRange(["--filter", filter]);
        if (noBuild) args.Add("--no-build");

        var result = RunDotNet(args, TestTimeout, cancellationToken: cancellationToken);
        return SummarizeTests(result);
    }

    /// <summary>
    /// Builds a program and runs it with these arguments and this input, until it ends or runs out of time.
    /// </summary>
    [Description(
        """
        Builds the given project and, if the build succeeds, runs it via `dotnet run --no-build` with the given command-line arguments and standard input, returning the exit code and captured output (or the compile-error summary instead, if the build failed). Use this specifically to reproduce and debug a runtime error or unexpected program output -- for checking whether code merely compiles, use DotNetBuild instead, and for automated tests use DotNetTest. The program is killed and reported as timed out if it runs longer than `timeoutSeconds` (default 60, max 600); stdin is closed after the given input is sent, so a prompt expecting more input will hang until the timeout.
        """)]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string DotNetRun(
        [Description("Relative path to the .csproj or its folder")] [ReadableInAudit]
        string project,
        [Description(
            "Arguments passed to the program, space separated; wrap an argument in double quotes to keep spaces")]
        string arguments = "",
        [Description("Text sent to the program's standard input (stdin is closed afterwards)")]
        string standardInput = "",
        [Description("Maximum seconds to let the program run before it is killed (default 60)")]
        int timeoutSeconds = 60,
        [Description("Build configuration, e.g. Debug or Release")] [ReadableInAudit]
        string configuration = "Debug",
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(project)) return MessageText.Format(DotNetToolMessage.DotNetProjectRequired);
        if (!TryResolveTarget(project, out var target, out var error)) return error;

        // Build separately so compile errors come back as a clean diagnostic summary.
        var build = RunDotNet(
            ["build", .. target, "-c", configuration, "-nologo", "-nodeReuse:false", "-v:q", "-clp:NoSummary"],
            BuildTimeout, cancellationToken: cancellationToken);
        if (build.ExitCode != 0) return SummarizeBuild(build, includeWarnings: false);

        var args = new List<string>
        {
            "run",
            "--project",
            target[0],
            "-c",
            configuration,
            "--no-build"
        };
        var programArgs = ProcessRunner.SplitArguments(arguments);
        if (programArgs.Count > 0) args.AddRange(["--", .. programArgs]);

        var result = RunDotNet(args, TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 1, MostSeconds)), standardInput,
            cancellationToken);
        var killed = new ProgramKilledHoles(timeoutSeconds);
        var exited = new ProcessExitCodeHoles(result.ExitCode);
        var sb = new StringBuilder();
        sb.AppendLine(result.TimedOut
            ? MessageText.Format(ToolMessage.ProgramKilled, killed)
            : MessageText.Format(ToolMessage.ProcessExitCode, exited));
        sb.AppendLine("--- output ---");
        sb.Append(result.Output.Trim());
        return Truncate(sb.ToString());
    }

    /// <summary>A project's packages, or only the outdated or the vulnerable ones.</summary>
    [Description(
        """
        Lists the NuGet packages referenced by a project via `dotnet list package`, optionally filtered to only outdated packages or only vulnerable ones (the vulnerability scan includes transitive dependencies). Use this to audit dependencies before deciding whether to upgrade or patch a package -- it only reports, it does not change anything (use DotNetAddPackage or DotNetRemovePackage for that).
        """)]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string DotNetListPackages(
        [Description("Relative path to a .sln/.csproj or folder; empty = workspace root")] [ReadableInAudit]
        string project = "",
        [Description("Filter: '' for all, 'outdated' or 'vulnerable'")]
        string filter = "",
        CancellationToken cancellationToken = default)
    {
        if (!TryResolveTarget(project, out var target, out var error)) return error;

        List<string> args = ["list", .. target, "package"];
        switch (filter.Trim().ToLowerInvariant())
        {
            case "": break;
            case "outdated": args.Add("--outdated"); break;
            case "vulnerable": args.AddRange(["--vulnerable", "--include-transitive"]); break;
            default: return MessageText.Format(DotNetToolMessage.DotNetPackageFilterInvalid);
        }

        var result = RunDotNet(args, PackageTimeout, cancellationToken: cancellationToken);
        return Truncate(FormatResult(result));
    }

    /// <summary>Adds a package to a project, at a version when one is given.</summary>
    [Description(
        """
        Adds a NuGet package reference to a project's .csproj via `dotnet add package`, installing the latest stable version unless a specific `version` is given. This modifies the project file and restores the package; use DotNetListPackages first if the current or latest version needs checking before deciding, since this tool does not report available versions.
        """)]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string DotNetAddPackage(
        [Description("Relative path to the .csproj or its folder")] [ReadableInAudit]
        string project,
        [Description("Package id, e.g. Newtonsoft.Json")] [ReadableInAudit]
        string packageId,
        [Description("Optional version; empty = latest stable")] [ReadableInAudit]
        string version = "")
    {
        if (!TryResolveTarget(project, out var target, out var error)) return error;
        List<string> args = ["add", .. target, "package", packageId];
        if (!string.IsNullOrWhiteSpace(version)) args.AddRange(["--version", version]);
        return Truncate(FormatResult(RunDotNet(args, PackageTimeout)));
    }

    /// <summary>Takes a package out of a project.</summary>
    [Description(
        """
        Removes a NuGet package reference from a project's .csproj via `dotnet remove package`. This only removes the reference -- it does not remove any using-directives or code that depends on the package, so a build or test afterward may reveal compile errors that still need fixing by hand.
        """)]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string DotNetRemovePackage(
        [Description("Relative path to the .csproj or its folder")] [ReadableInAudit]
        string project,
        [Description("Package id to remove")] [ReadableInAudit]
        string packageId)
    {
        if (!TryResolveTarget(project, out var target, out var error)) return error;
        return Truncate(FormatResult(RunDotNet(["remove", .. target, "package", packageId], RemoveTimeout)));
    }

    /// <summary>Where dotnet runs: the folder ACP set (<c>AGENT_WORKING_DIRECTORY</c>), or the workspace.</summary>
    private string WorkingDirectory =>
        Environment.GetEnvironmentVariable("AGENT_WORKING_DIRECTORY") is { Length: > 0 } dir ? dir : _workspaceRoot;

    /// <summary>Resolves a project/solution/folder path, refusing anything outside the working directory.</summary>
    internal bool TryResolveTarget(string project, out string[] target, out string error)
    {
        // The model may leave the path out, which is the working directory itself.
        string given = project ?? "";
        target = [];
        var workspace = new WorkspaceBoundary(WorkingDirectory);
        if (!workspace.TryResolve(given, out string full, out error)) return false;

        if (!File.Exists(full) && !Directory.Exists(full))
        {
            var missing = new DotNetProjectNotFoundHoles(given);
            error = MessageText.Format(DotNetToolMessage.DotNetProjectNotFound, missing);
            return false;
        }

        target = [full];
        return true;
    }

    /// <summary>
    /// A build told in short: whether it passed, how many errors and warnings, the errors themselves and, when asked,
    /// the warnings, so the model reads what matters and not MSBuild's noise.
    /// </summary>
    internal static string SummarizeBuild(ProcessRunner.Result result, bool includeWarnings)
    {
        var timedOut = new TimedOutWithOutputHoles(Tail(result.Output));
        if (result.TimedOut) return MessageText.Format(DotNetToolMessage.TimedOutWithOutput, timedOut);

        var diagnostics = DiagnosticLine.Matches(result.Output)
            .Select(m => (Kind: m.Groups["kind"].Value, Text: m.Groups["text"].Value.Trim()))
            .Distinct()
            .ToList();
        var errors = diagnostics.Where(d => d.Kind == "error").Select(d => d.Text).ToList();
        var warnings = diagnostics.Where(d => d.Kind == "warning").Select(d => d.Text).ToList();

        var failed = new BuildFailedHoles(result.ExitCode);
        var sb = new StringBuilder();
        sb.AppendLine(result.ExitCode == 0
            ? MessageText.Format(DotNetToolMessage.BuildSucceeded)
            : MessageText.Format(DotNetToolMessage.BuildFailed, failed));
        sb.AppendLine($"{errors.Count} error(s), {warnings.Count} warning(s).");
        foreach (var e in errors.Take(MostErrorsShown)) sb.AppendLine(e);
        if (includeWarnings) AppendWarnings(sb, warnings);

        // A failure with no parsed diagnostics (e.g. missing SDK, bad path): show the raw tail instead.
        if (result.ExitCode != 0 && errors.Count == 0) sb.AppendLine(Tail(result.Output));
        return Truncate(sb.ToString().TrimEnd());
    }

    /// <summary>Writes the first warnings, and how many more there were when there are too many to show.</summary>
    private static void AppendWarnings(StringBuilder sb, IReadOnlyList<string> warnings)
    {
        foreach (var w in warnings.Take(MostWarningsShown)) sb.AppendLine(w);
        if (warnings.Count <= MostWarningsShown) return;

        var more = new MoreWarningsHoles(warnings.Count - MostWarningsShown);
        sb.AppendLine(MessageText.Format(DotNetToolMessage.MoreWarnings, more));
    }

    /// <summary>
    /// A test run told in short: the totals and the failures with their stacks, or the build's errors when it never
    /// got to run.
    /// </summary>
    internal static string SummarizeTests(ProcessRunner.Result result)
    {
        var timedOut = new TestRunTimedOutHoles(Tail(result.Output));
        if (result.TimedOut) return MessageText.Format(DotNetToolMessage.TestRunTimedOut, timedOut);

        var lines = result.Output.Split('\n').Select(l => l.TrimEnd('\r')).ToList();

        // Compile errors stop the run before any tests execute.
        if (DiagnosticLine.Matches(result.Output).Any(m => m.Groups["kind"].Value == "error"))
        {
            var build = new BuildFailedBeforeTestsHoles(SummarizeBuild(result, includeWarnings: false));
            return MessageText.Format(DotNetToolMessage.BuildFailedBeforeTests, build);
        }

        var sb = new StringBuilder();
        foreach (var summary in lines.Where(l =>
                     Regex.IsMatch(l, @"^\s*(Passed!|Failed!|Total tests:|\s*Passed:|\s*Failed:|\s*Skipped:)")))
            sb.AppendLine(summary.Trim());

        // Each failed test block starts with "  Failed <name>" and runs until the next test result line.
        bool inFailure = false;
        int failures = 0;
        foreach (var line in lines)
        {
            var startsAFailure = Regex.IsMatch(line, @"^\s{2}Failed\s+\S");
            // Past the last failure shown, one line says there are more, and the rest are left out.
            if (startsAFailure && ++failures > MostFailuresShown)
            {
                sb.AppendLine(MessageText.Format(DotNetToolMessage.MoreFailures));
                break;
            }

            if (startsAFailure)
            {
                inFailure = true;
                sb.AppendLine().AppendLine(line.Trim());
                continue;
            }

            if (inFailure && Regex.IsMatch(line, @"^\s{2}(Passed|Skipped)\s+\S|^(Passed!|Failed!)|^Results File"))
            {
                inFailure = false;
                continue;
            }

            if (inFailure && !string.IsNullOrWhiteSpace(line)) sb.AppendLine(line);
        }

        if (sb.Length == 0)
            sb.AppendLine(
                result.ExitCode == 0 ? MessageText.Format(DotNetToolMessage.TestsPassed) : Tail(result.Output));
        else if (result.ExitCode != 0 && failures == 0) sb.AppendLine(Tail(result.Output));
        return Truncate(sb.ToString().TrimEnd());
    }

    /// <summary>
    /// Dotnet without its telemetry, its logo or its live console, so its output is only what happened.
    /// </summary>
    private static readonly Dictionary<string, string> DotNetEnvironment = new()
    {
        ["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1",
        ["DOTNET_NOLOGO"] = "1",
        ["MSBUILDTERMINALLOGGER"] = "off",
    };

    /// <summary>
    /// Runs dotnet with these arguments in the working folder, for at most this long. A package edit hands in no token,
    /// so a stopped call never leaves a project file half changed.
    /// </summary>
    private ProcessRunner.Result RunDotNet(IEnumerable<string> args, TimeSpan timeout, string? standardInput = null,
        CancellationToken cancellationToken = default) =>
        ProcessRunner.Run("dotnet", args, WorkingDirectory, timeout, _account, standardInput, DotNetEnvironment,
            cancellationToken);

    /// <summary>What a short dotnet command said: its output, or why it failed.</summary>
    /// <remarks>Guard clauses (Fowler), one a way it can end, so no conditional sits inside another.</remarks>
    private static string FormatResult(ProcessRunner.Result result)
    {
        var timedOut = new TimedOutWithOutputHoles(Tail(result.Output));
        if (result.TimedOut) return MessageText.Format(DotNetToolMessage.TimedOutWithOutput, timedOut);
        var failed = new ExitCodeHoles(result.ExitCode, result.Output.Trim());
        if (result.ExitCode != 0) return MessageText.Format(ToolMessage.ExitCode, failed);
        if (string.IsNullOrWhiteSpace(result.Output)) return MessageText.Format(ToolMessage.SucceededNoOutput);
        return result.Output.Trim();
    }

    /// <summary>The last of a command's output, where its failure usually is.</summary>
    private static string Tail(string text) => ProcessRunner.Tail(text);

    /// <summary>A result cut to the most the model is handed.</summary>
    private static string Truncate(string text) => ProcessRunner.Truncate(text, MaxOutputChars);
}
