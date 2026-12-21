using static LouisAgent.Packages.IntegrationTests.PackedFramework;

namespace LouisAgent.Packages.IntegrationTests;

/// <summary>
/// A project outside the repository, built from the packed folder alone, records a live run of its own agent's eval
/// through its API's routes and replays it there, then replays the recording on disk in a process of its own with no
/// model, as a product keeps its evals. A recording that no longer answers, and a build without its eval file, fail
/// loudly.
/// </summary>
[Category("Integration")]
public class ConsumerReplaysAnEvalTests
{
    /// <summary>The eval's name, as its file names it and the replay's failure says it.</summary>
    private const string Eval = "night";

    /// <summary>The Consume packages workflow's job that writes the project and checks it from the feed.</summary>
    private const string EvalJob = "evals";

    /// <summary>The project's file, among the files the workflow writes.</summary>
    private const string ProjectFile = "Night.Tests.csproj";

    /// <summary>The project's test that records a live run through the routes, then replays it through them.</summary>
    private const string RecordTest = "RecordsALiveRun_AndReplaysItThroughTheRoutes";

    /// <summary>The project's test that replays the recording on disk with no model, in a process of its own.</summary>
    private const string ReplayTest = "ReplaysTheRecordingOnDisk_WithNoModel";

    /// <summary>The project's test that starts the eval on a build without its file, which must be refused.</summary>
    private const string NotFoundTest = "WithoutItsEvalFile_AStartIsNotFound_AndRecordsNothing";

    /// <summary>Where the live run's recordings are kept in the project, as a product keeps them in git.</summary>
    private const string Recordings = "recordings";

    /// <summary>How the project file's line that embeds the eval file is told from the others.</summary>
    private const string EvalFileItem = ".eval.json";

    /// <summary>What a dotnet test run prints when one test ran and passed, its spaces taken down to one.</summary>
    private const string OnePassed = "Failed: 0, Passed: 1, Skipped: 0, Total: 1,";

    /// <summary>The four eval packages, which the project must restore as packages at this run's version.</summary>
    private static readonly string[] EvalPackages =
        ["LouisAgent.Evals.Contracts", "LouisAgent.Evals", "LouisAgent.Api.Evals", "LouisAgent.Api.Evals.Testing"];

    /// <summary>
    /// The versions the workflow fills into the project file from its inputs, the engine's, the test helpers' and the
    /// two eval packages', each set to this run's here.
    /// </summary>
    private static readonly string[] VersionHoles =
        ["$VERSION", "$TESTING_VERSION", "$EVALS_VERSION", "$EVALS_TESTING_VERSION"];

    /// <summary>The project, written and its live run recorded once, for each test that needs the recording.</summary>
    private static readonly Lazy<string> Recorded = new(Record);

    /// <summary>
    /// The live run through the routes holds exactly the eval's one conversation with its facts met, its tool ran and
    /// its recordings are on disk, and its replay through the routes has the same marks; then, in a second process, the
    /// recording alone replays with a model that fails if called and hands back exactly that conversation. The four
    /// eval packages came from the folder as packages, at this run's version.
    /// </summary>
    [Test]
    public void AProjectOutside_RecordsAnEval_AndReplaysItWithNoModel()
    {
        string project = Recorded.Value;

        string replayed = RunDotnet(project, "test", "--filter", $"Name={ReplayTest}");

        var restored = ListRestoredPackages(project);
        Assert.Multiple(() =>
        {
            Assert.That(CollapseSpaces(replayed), Does.Contain(OnePassed), replayed);
            foreach (string package in EvalPackages)
                Assert.That(restored, Does.Contain($"{package}/{PackedVersion}"));
        });
    }

    /// <summary>
    /// A recorded answer gone since the live run: the replay in its own process fails, saying a live run is needed, and
    /// never passes.
    /// </summary>
    [Test]
    public void AReplay_WhoseRecordedAnswerIsGone_FailsSayingALiveRunIsNeeded()
    {
        string answers = Path.Combine(Recorded.Value, Recordings, Eval, "answers");
        string answer = Directory.EnumerateFiles(answers).Order(StringComparer.Ordinal).First();
        string aside = Path.Combine(Root, "answer-set-aside.json");

        // The answer is set aside for this test only, so the others still replay the whole recording.
        File.Move(answer, aside);
        try
        {
            bool passed = TryRunDotnet(Recorded.Value, out string printed, "test", "--filter", $"Name={ReplayTest}");

            Assert.Multiple(() =>
            {
                Assert.That(passed, Is.False, printed);
                Assert.That(printed, Does.Contain("out of date and a live run is needed"));
            });
        }
        finally
        {
            File.Move(aside, answer);
        }
    }

    /// <summary>
    /// The same project built without its eval file, keeping the good recordings: its host starts, a start of the eval
    /// through the routes is not found and records nothing, and the replay fails naming the eval its catalogue lacks.
    /// </summary>
    [Test]
    public void AProjectWithoutItsEvalFile_RefusesItsStart_AndItsReplayNamesTheEvalMissing()
    {
        string project = Write("night-without-its-eval", withEvalFile: false);

        string refused = RunDotnet(project, "test", "--filter", $"Name={NotFoundTest}");
        CopyFolder(Path.Combine(Recorded.Value, Recordings), Path.Combine(project, Recordings));
        bool passed = TryRunDotnet(project, out string printed, "test", "--filter", $"Name={ReplayTest}");

        Assert.Multiple(() =>
        {
            Assert.That(CollapseSpaces(refused), Does.Contain(OnePassed), refused);
            Assert.That(passed, Is.False, printed);
            Assert.That(printed, Does.Contain($"The catalogue holds no eval named '{Eval}'"));
        });
    }

    /// <summary>
    /// Writes the project and records its live run in a process of its own, failing with what it printed.
    /// </summary>
    private static string Record()
    {
        string project = Write(Eval);
        string recorded = RunDotnet(project, "test", "--filter", $"Name={RecordTest}");
        Assert.That(CollapseSpaces(recorded), Does.Contain(OnePassed), recorded);
        return project;
    }

    /// <summary>
    /// What a run printed with each run of spaces taken down to one, so its summary reads the same however its numbers
    /// are padded.
    /// </summary>
    private static string CollapseSpaces(string printed) =>
        string.Join(' ', printed.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Copies a folder and everything in it, as a person copies recordings into another checkout.</summary>
    private static void CopyFolder(string from, string to)
    {
        foreach (string file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            string target = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    /// <summary>
    /// Writes the Consume packages workflow's eval project into a folder of this run's root, knowing only the packed
    /// folder and nuget.org: a night agent whose voice and eval file its assembly embeds, its own pack with one tool,
    /// and its three tests. Built without its eval file, it embeds only the voice, though the file stays on disk.
    /// </summary>
    private static string Write(string name, bool withEvalFile = true)
    {
        string project = Path.Combine(Root, name);
        Directory.CreateDirectory(project);
        WriteSources(project, Feed);

        var files = ReadWorkflowFiles(EvalJob);
        Assert.That(files, Does.ContainKey(ProjectFile), $"the workflow writes no {ProjectFile}");
        foreach (var (file, text) in files)
        {
            string path = Path.Combine(project, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, file == ProjectFile ? FillVersions(text, withEvalFile) : text);
        }

        return project;
    }

    /// <summary>
    /// The workflow's project file with every version it fills from its inputs at this run's, and built without its
    /// eval file, the line that embeds it left out.
    /// </summary>
    private static string FillVersions(string projectFile, bool withEvalFile)
    {
        string filled = VersionHoles.Aggregate(projectFile, (text, hole) => text.Replace(hole, PackedVersion));
        Assert.That(filled, Does.Not.Contain("\"$"), "the workflow's project file has a version this test can't fill");
        var lines = filled.Split('\n').Where(line => withEvalFile || !line.Contains(EvalFileItem));
        return string.Join('\n', lines);
    }
}
