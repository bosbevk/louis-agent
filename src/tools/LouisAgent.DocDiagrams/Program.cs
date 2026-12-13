using System.Globalization;
using LouisAgent.Abstractions.Messages;
using LouisAgent.DocDiagrams;
using LouisAgent.DocDiagrams.Arguments;
using LouisAgent.DocDiagrams.Messages;
using LouisAgent.DocDiagrams.Messages.Holes;
using LouisAgent.DocDiagrams.Mermaid;

// Draws every doc's diagram (CL60.1): each diagrams/*.json under the framework's docs, each demo's and the packs'
// becomes the SVG beside it, written only when it changed. Run it after changing a diagram, and commit what it
// writes; --check writes nothing and fails naming a stale one, as the docs' test does. "--docs <folder>" draws
// (or checks) only the diagrams under that one folder, such as another repository's docs, and never looks for this
// solution; printed paths are then relative to that folder. "import" reads each Mermaid flowchart in the docs named
// once into a JSON beside it (CL60.2), draws it, and says the link that takes its place.
//
//   dotnet run --project src/tools/LouisAgent.DocDiagrams [--check]
//   dotnet run --project src/tools/LouisAgent.DocDiagrams -- --docs ../louis-planning/louis-agent/docs [--check]
//   dotnet run --project src/tools/LouisAgent.DocDiagrams -- import src/docs/projects/LouisAgent.Core.md
const string importCommand = "import";

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (!DiagramRequest.TryParse(args, FindRepoRoot, out var request, out string refusal))
{
    Console.Error.WriteLine(refusal);
    return 1;
}

string relativeTo = request.RelativeTo;
bool check = request.Check;
if (args.FirstOrDefault() == importCommand) return Import(args[1..]);

var counts = Enum.GetValues<SyncOutcome>().ToDictionary(outcome => outcome, _ => 0);
int failed = 0;
foreach (string json in DiagramSync.Find(request.Roots))
{
    string relative = Path.GetRelativePath(relativeTo, json).Replace('\\', '/');
    try
    {
        var outcome = DiagramSync.Sync(json, check);
        counts[outcome]++;
        if (outcome == SyncOutcome.Written)
        {
            var written = new PathHoles(Path.ChangeExtension(relative, ".svg"));
            Console.WriteLine(MessageText.Format(DocDiagramsUserText.Written, written));
        }

        if (outcome == SyncOutcome.Stale)
        {
            var stale = new PathHoles(relative);
            Console.Error.WriteLine(MessageText.Format(DocDiagramsUserText.Stale, stale));
        }
    }
    catch (InvalidDataException ex)
    {
        failed++;
        var unreadable = new UnreadableHoles(relative, ex.Message);
        Console.Error.WriteLine(MessageText.Format(DocDiagramsUserText.Unreadable, unreadable));
    }
}

var summary = new SummaryHoles(counts[SyncOutcome.Written], counts[SyncOutcome.Unchanged],
    counts[SyncOutcome.Stale], failed);
Console.WriteLine(MessageText.Format(DocDiagramsUserText.Summary, summary));
return counts[SyncOutcome.Stale] + failed == 0 ? 0 : 1;

// Each doc's flowcharts written as JSON and drawn, with the link that takes each block's place; 1 if one can't be read.
int Import(string[] docs)
{
    int unread = 0;
    foreach (string doc in docs.Select(Path.GetFullPath))
    {
        string relative = Path.GetRelativePath(relativeTo, doc).Replace('\\', '/');
        try
        {
            foreach (var imported in MermaidImport.Write(doc))
            {
                DiagramSync.Sync(imported.Json, check: false);
                string json = Path.GetRelativePath(relativeTo, imported.Json).Replace('\\', '/');
                var importedLines = new ImportedHoles(json, imported.Block.Start, imported.Block.End, relative,
                    imported.Link);
                Console.WriteLine(MessageText.Format(DocDiagramsUserText.Imported, importedLines));
            }
        }
        catch (InvalidDataException ex)
        {
            unread++;
            var unreadable = new UnreadableHoles(relative, ex.Message);
            Console.Error.WriteLine(MessageText.Format(DocDiagramsUserText.Unreadable, unreadable));
        }
    }

    return unread == 0 ? 0 : 1;
}

// The folder holding the solution, found upward from where the tool runs.
static string FindRepoRoot()
{
    var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
    while (!File.Exists(Path.Combine(dir.FullName, "louis-agent-solution.sln"))) dir = dir.Parent!;
    return dir.FullName;
}
