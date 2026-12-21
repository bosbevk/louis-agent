namespace LouisAgent.Core.Tests.Layout.Reading;

/// <summary>
/// One thing a file depends on: the name it reaches, how, and where that is written. Both readers hand these back, a
/// C# file's and a project file's, so a rule asks one record and knows nothing of how the file was read.
/// </summary>
/// <param name="Target">
/// The namespace or type a C# file names, or the project or package a project file references; a project's name is
/// its namespace, so a rule asks both the same question.
/// </param>
/// <param name="Kind">How the file reaches it.</param>
/// <param name="Where">The file and the line, for a failure's message.</param>
/// <param name="File">
/// For a project reference read from disk, the file it points at, from the repo's root with forward slashes, so a
/// rule can ask which folder a project lives in; none for anything else.
/// </param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0129-a-project-is-named-for-its-namespace.md">ADR 0129: a project is named for its namespace</seealso>
public sealed record Dependency(string Target, DependencyKind Kind, string Where, string? File = null)
{
    /// <summary>
    /// Whether a project reference keeps all of the project's assets to itself (<c>PrivateAssets</c> all), so a
    /// package packed from it neither names the project nor carries its DLL.
    /// </summary>
    public bool IsPrivate { get; init; }

    /// <summary>
    /// Whether it reaches that namespace or one under it, on a dot: <c>LouisAgent.Packs</c> reaches
    /// <c>LouisAgent.Packs.Web</c>, never <c>LouisAgent.PacksExtra</c>.
    /// </summary>
    public bool Reaches(string prefix) =>
        Target == prefix || Target.StartsWith($"{prefix}.", StringComparison.Ordinal);

    /// <summary>
    /// The first name after a root it reaches: <c>Prompting</c> for <c>LouisAgent.Core.Prompting.Roles</c> under
    /// <c>LouisAgent.Core</c>; none for the root itself or a name outside it.
    /// </summary>
    public string? FolderUnder(string root)
    {
        if (Target == root || !Reaches(root)) return null;
        return Target[(root.Length + 1)..].Split('.')[0];
    }

    /// <summary>
    /// Whether one of the dotted parts of its name is that word: <c>Evals</c> in <c>LouisAgent.Evals.Contracts</c>,
    /// never in <c>LouisAgent.EvalReplay</c>.
    /// </summary>
    public bool Names(string part) => Target.Split('.').Contains(part);

    /// <summary>Whether it reaches a pack or an identity, which core, a pack and the contracts may not.</summary>
    public bool ReachesAPackOrAnIdentity => Reaches("LouisAgent.Packs") || Reaches("LouisAgent.Identities");

    /// <summary>The dependency as a rule's failure line shows it.</summary>
    public override string ToString() => $"{Where}: {Kind} {Target}";
}
