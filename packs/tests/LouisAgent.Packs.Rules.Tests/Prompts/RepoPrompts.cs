namespace LouisAgent.Packs.Rules.Tests.Prompts;

/// <summary>
/// Every built-in prompt in this repository, read from the disk: the engine's and its tests', the packs' and the
/// identities', each by its path in its project.
/// </summary>
internal static class RepoPrompts
{
    /// <summary>
    /// The projects that carry prompts of their own: the engine and its tests, the packs, and the identities.
    /// </summary>
    private static IEnumerable<string> ProjectFolders() =>
        new[] { "src/engine/LouisAgent.Core", "src/tests/engine/LouisAgent.Core.Tests" }
            .Select(project => Path.Combine(TestPaths.RepoRoot, project))
            .Concat(new[] { "packs/tools", "src/site" }
                .Select(folder => Path.Combine(TestPaths.RepoRoot, folder))
                .Concat(TestPaths.Demos().Select(demo => Path.Combine(demo, "identity")))
                .Where(Directory.Exists)
                .SelectMany(Directory.EnumerateDirectories));

    /// <summary>
    /// Every prompt, by its path in its project, from the prompt folders its project file embeds, the folders'
    /// READMEs aside.
    /// </summary>
    public static List<(string Path, string Text)> All() =>
    [
        .. ProjectFolders()
            .SelectMany(project => TestPaths.PromptFiles(project)
                .Select(file => (Path: file, Text: File.ReadAllText(Path.Combine(project, file)))))
            .Where(prompt => !prompt.Path.EndsWith("README.md", StringComparison.Ordinal))
    ];
}
