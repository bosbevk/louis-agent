using YamlDotNet.RepresentationModel;

namespace LouisAgent.Core.IntegrationTests.Projects.Publishing;

/// <summary>
/// A step of the publish workflow's publish job, read out of the workflow itself, so a test runs what GitHub runs.
/// </summary>
internal static class WorkflowStep
{
    private const string Workflow = ".github/workflows/publish-packages.yml";

    /// <summary>The script of the step with this name; a step that isn't there fails the test.</summary>
    public static string ReadScript(string name)
    {
        var stream = new YamlStream();
        using var reader = new StringReader(File.ReadAllText(Path.Combine(TestPaths.RepoRoot, Workflow)));
        stream.Load(reader);

        var steps = (YamlSequenceNode)stream.Documents[0].RootNode["jobs"]["publish"]["steps"];
        var step = steps.OfType<YamlMappingNode>()
            .FirstOrDefault(step => step.Children.TryGetValue("name", out var found) && found.ToString() == name);
        if (step is null) Assert.Fail($"the publish job has no step \"{name}\"");
        return ((YamlScalarNode)step!["run"]).Value!;
    }
}
