using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LouisAgent.Core.Tests.Layout.Reading;

/// <summary>
/// A C# file read as a syntax tree: its namespace, its top-level types and what it depends on, a using or a name of
/// ours written out in code. A string or a comment is no node of the tree, so what one only says never counts; a
/// branch under <c>#if</c> is read in every build that could compile it (<see cref="CompiledBranches"/>).
/// </summary>
/// <remarks>
/// A Gateway: the one place that knows a C# file is read by Roslyn. The rules ask its <see cref="Dependency"/>
/// records, so a using is the same question whichever of its four forms it takes, and a rule never parses text.
/// A type reached only through <c>var</c> has no name in the file, and the project reference that lets it in is
/// held by the project's rules.
/// </remarks>
/// <param name="Where">The file's path, as a failure names it.</param>
/// <param name="Namespaces">
/// Every namespace a build of the file could compile it into, each in full, file-scoped, a block, a sibling block or
/// blocks nested, and each once; none among them when a build puts code outside every namespace.
/// </param>
/// <param name="TopLevelTypes">The types declared outside any other type, by name.</param>
/// <param name="Dependencies">Every using, then every name of ours written out in code, in the file's order.</param>
/// <param name="SetsProcessArguments">
/// Whether it names <c>ProcessStartInfo</c> and sets an <c>Arguments</c> property, which builds a process's command
/// line as one string.
/// </param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
public sealed record CodeFile(
    string Where,
    IReadOnlyList<string?> Namespaces,
    IReadOnlyList<string> TopLevelTypes,
    IReadOnlyList<Dependency> Dependencies,
    bool SetsProcessArguments)
{
    /// <summary>
    /// Every type the file declares that holds code, a class, a record, a struct or an interface, a nested one too,
    /// by name, in the file's order; an enum names a choice and a delegate a call's shape, so neither is one.
    /// </summary>
    public IReadOnlyList<string> CodeTypes { get; init; } = [];

    /// <summary>
    /// Whether it makes a <c>ProcessStartInfo</c> or starts a program by its name, rather than starting what
    /// <c>ProcessRunner</c> built.
    /// </summary>
    public bool BuildsAProcessStart { get; init; }

    /// <summary>Names a layer can reach through an enclosing namespace, without a using.</summary>
    private IReadOnlyList<(string Scope, Dependency Name)> RelativeNames { get; init; } = [];

    /// <summary>The first name of every namespace of ours.</summary>
    private const string OurRoot = "LouisAgent";

    /// <summary>
    /// Reads a C# file's text, every branch a build could compile: what any of them holds counts, once.
    /// </summary>
    public static CodeFile Parse(string source, string where)
    {
        var reads = CompiledBranches.Of(source, where).Select(root => Read(root, where)).ToList();
        return new CodeFile(where, [.. reads.SelectMany(read => read.Namespaces).Distinct()],
            [.. reads.SelectMany(read => read.TopLevelTypes).Distinct()],
            [.. reads.SelectMany(read => read.Dependencies).Distinct()],
            reads.Any(read => read.SetsProcessArguments))
        {
            RelativeNames = [.. reads.SelectMany(read => read.RelativeNames).Distinct()],
            CodeTypes = [.. reads.SelectMany(read => read.CodeTypes).Distinct()],
            BuildsAProcessStart = reads.Any(read => read.BuildsAProcessStart),
        };
    }

    /// <summary>
    /// Reads every C# file of a project's folder, each by its path inside it, its build output left out.
    /// </summary>
    public static IReadOnlyList<CodeFile> ReadAll(string projectFolder) =>
        Directory.EnumerateFiles(projectFolder, "*.cs", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(projectFolder, path).Replace('\\', '/'))
            .Where(file => !file.StartsWith("bin/", StringComparison.Ordinal) &&
                           !file.StartsWith("obj/", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(file => Parse(File.ReadAllText(Path.Combine(projectFolder, file)), file))
            .ToList();

    /// <summary>
    /// Each folder of a project the file reaches, once, by the first dependency that reaches it, its project's usings
    /// counted too. A name counts only when that project is the engine project that owns it.
    /// </summary>
    public IEnumerable<(string Folder, Dependency Dependency)> FindFoldersReached(string root,
        IEnumerable<Dependency> projectUsings, EngineNamespaces owners, IEnumerable<string> folders) =>
        Dependencies.Concat(RelativeTargets(root, folders)).Concat(projectUsings)
            .Where(dependency => owners.OwnerOf(dependency.Target) == root)
            .Select(dependency => (Folder: dependency.FolderUnder(root), Dependency: dependency))
            .Where(reach => reach.Folder is not null)
            .Select(reach => (Folder: reach.Folder!, reach.Dependency))
            .DistinctBy(reach => reach.Folder);

    /// <summary>What one tree of the file holds.</summary>
    private static CodeFile Read(CompilationUnitSyntax root, string where)
    {
        var usings = root.DescendantNodes().OfType<UsingDirectiveSyntax>()
            .Where(directive => directive.NamespaceOrType is not null)
            .Select(directive => new Dependency(Plain(directive.NamespaceOrType!), KindOf(directive),
                $"{where}:{LineOf(directive)}"));
        var names = root.DescendantNodes().Where(IsAWrittenOutName).ToList();
        var written = names.Where(StartsWithOurs)
            .Select(name => new Dependency(Plain(name), DependencyKind.QualifiedName, $"{where}:{LineOf(name)}"));
        var declared = NamespacesOf(root);
        var types = root.DescendantNodes().OfType<MemberDeclarationSyntax>()
            .Where(member => member.Parent is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax)
            .Select(NameOf)
            .OfType<string>()
            .ToList();
        var codeTypes = root.DescendantNodes().OfType<TypeDeclarationSyntax>()
            .Select(type => type.Identifier.Text)
            .ToList();
        return new CodeFile(where, declared, types, [.. usings, .. written], SetsArguments(root))
        {
            RelativeNames = [.. names.SelectMany(name => RelativeName(name, where))],
            CodeTypes = codeTypes,
            BuildsAProcessStart = BuildsStart(root),
        };
    }

    /// <summary>
    /// Every namespace the file declares, each in full as the compiler names it: a sibling block as much as the first,
    /// a nested block joined to the blocks around it, and an enclosing block that holds a member of its own beside
    /// them; a block that holds only other namespaces is none of the file's own. None counts when code also sits
    /// outside every namespace, or the file declares none.
    /// </summary>
    private static IReadOnlyList<string?> NamespacesOf(CompilationUnitSyntax root)
    {
        var declared = root.DescendantNodes().OfType<BaseNamespaceDeclarationSyntax>()
            .Where(declaration => !OnlyNests(declaration))
            .Select(FullNameOf)
            .ToList();
        bool outside = declared.Count == 0 || root.Members.Any(member => member is not BaseNamespaceDeclarationSyntax);
        return outside ? [.. declared, null] : [.. declared];
    }

    /// <summary>Whether a namespace block holds other namespaces and nothing of its own.</summary>
    private static bool OnlyNests(BaseNamespaceDeclarationSyntax declaration) =>
        declaration.Members.Count > 0 && declaration.Members.All(member => member is BaseNamespaceDeclarationSyntax);

    /// <summary>
    /// A namespace declaration's full name: the names of the blocks around it, outermost first, then its own.
    /// </summary>
    private static string FullNameOf(BaseNamespaceDeclarationSyntax declaration) =>
        string.Join('.', declaration.AncestorsAndSelf().OfType<BaseNamespaceDeclarationSyntax>().Reverse()
            .Select(block => Plain(block.Name)));

    /// <summary>How a using reaches: a global one reaches every file, so it is named first of the four.</summary>
    private static DependencyKind KindOf(UsingDirectiveSyntax directive) => directive switch
    {
        _ when directive.GlobalKeyword.IsKind(SyntaxKind.GlobalKeyword) => DependencyKind.GlobalUsing,
        { Alias: not null } => DependencyKind.AliasUsing,
        _ when directive.StaticKeyword.IsKind(SyntaxKind.StaticKeyword) => DependencyKind.StaticUsing,
        _ => DependencyKind.Using,
    };

    /// <summary>
    /// A whole dotted name in code: the outermost of its chain, never one inside a using or
    /// the namespace's own name, which are counted as what they are.
    /// </summary>
    private static bool IsAWrittenOutName(SyntaxNode node) =>
        node is QualifiedNameSyntax or MemberAccessExpressionSyntax
        && node.Parent is not (QualifiedNameSyntax or MemberAccessExpressionSyntax or BaseNamespaceDeclarationSyntax)
        && !node.Ancestors().OfType<UsingDirectiveSyntax>().Any();

    /// <summary>
    /// A relative type name as each enclosing namespace could supply it. The layer rules recognise only folders
    /// of the project that owns the name. A member access such as Web.Search can be a property on an object.
    /// </summary>
    private static IEnumerable<(string, Dependency)> RelativeName(SyntaxNode name, string where)
    {
        // A static call through a folder names at least the folder, the type and the member.
        if (name is MemberAccessExpressionSyntax { Expression: not MemberAccessExpressionSyntax }) yield break;
        var first = name;
        while (first is MemberAccessExpressionSyntax access) first = access.Expression;
        while (first is QualifiedNameSyntax qualified) first = qualified.Left;
        if (first is not IdentifierNameSyntax identifier || identifier.Identifier.Text == OurRoot) yield break;

        var enclosing = name.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().FirstOrDefault();
        if (enclosing is null) yield break;

        yield return (FullNameOf(enclosing),
            new Dependency(Plain(name), DependencyKind.QualifiedName, $"{where}:{LineOf(name)}"));
    }

    /// <summary>Each relative name resolved against the project's folders, nearest enclosing namespace first.</summary>
    private IEnumerable<Dependency> RelativeTargets(string root, IEnumerable<string> folders)
    {
        foreach (var (scope, name) in RelativeNames)
        {
            // A namespace below the project root can reach only its own concern until the search reaches the root.
            if (scope != root && !scope.StartsWith($"{root}.", StringComparison.Ordinal)) continue;
            string prefix = root;
            while (true)
            {
                var target = name with { Target = $"{prefix}.{name.Target}" };
                if (target.FolderUnder(root) is { } folder && folders.Contains(folder))
                {
                    yield return target;
                    break;
                }

                int dot = prefix.LastIndexOf('.');
                if (dot < 0) break;
                prefix = prefix[..dot];
            }
        }
    }

    /// <summary>Whether the leftmost part of a dotted name is ours, <c>global::</c> or not.</summary>
    private static bool StartsWithOurs(SyntaxNode node) => node switch
    {
        QualifiedNameSyntax name => StartsWithOurs(name.Left),
        MemberAccessExpressionSyntax access => StartsWithOurs(access.Expression),
        AliasQualifiedNameSyntax alias => StartsWithOurs(alias.Name),
        IdentifierNameSyntax identifier => identifier.Identifier.Text == OurRoot,
        _ => false,
    };

    /// <summary>Whether the file names a process's start and sets an Arguments property, a comparison aside.</summary>
    private static bool SetsArguments(CompilationUnitSyntax root) =>
        root.DescendantNodes().OfType<IdentifierNameSyntax>()
            .Any(identifier => identifier.Identifier.Text == "ProcessStartInfo")
        && root.DescendantNodes().OfType<AssignmentExpressionSyntax>()
            .Any(set => set.IsKind(SyntaxKind.SimpleAssignmentExpression) && SetName(set.Left) == "Arguments");

    /// <summary>
    /// A <c>ProcessStartInfo</c> made here, by its name or by a bare <c>new()</c> its declaration names; a process's
    /// <c>StartInfo</c> set here, other than to what <c>ProcessRunner</c> built; or a program started by its name.
    /// </summary>
    private static bool BuildsStart(CompilationUnitSyntax root) =>
        root.DescendantNodes().Any(node => node switch
        {
            ObjectCreationExpressionSyntax made => IsStartInfo(made.Type),
            ImplicitObjectCreationExpressionSyntax { Parent.Parent.Parent: VariableDeclarationSyntax declared } =>
                IsStartInfo(declared.Type),
            AssignmentExpressionSyntax set => SetsStartInfo(set),
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access } call =>
                IsProcessStart(access) && StartsByName(call.ArgumentList.Arguments),
            _ => false,
        });

    /// <summary>
    /// A set of a process's <c>StartInfo</c>, or of anything inside one; setting it whole to what
    /// <c>ProcessRunner</c> built is no start of the file's own.
    /// </summary>
    private static bool SetsStartInfo(AssignmentExpressionSyntax set) => set.Left switch
    {
        IdentifierNameSyntax { Identifier.Text: "StartInfo" } => !Plain(set.Right).StartsWith("ProcessRunner."),
        MemberAccessExpressionSyntax access => access.Expression.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>()
            .Any(name => name.Identifier.Text == "StartInfo"),
        _ => false,
    };

    /// <summary><c>Start</c> called on <c>Process</c>, plain or in full.</summary>
    private static bool IsProcessStart(MemberAccessExpressionSyntax access) =>
        access.Name.Identifier.Text == "Start" && Plain(access.Expression).Split('.')[^1] == "Process";

    /// <summary>The type written is <c>ProcessStartInfo</c>, plain or in full.</summary>
    private static bool IsStartInfo(TypeSyntax type) => Plain(type).Split('.')[^1] == "ProcessStartInfo";

    /// <summary><c>Process.Start</c> given a program's name in a string, or more than one argument.</summary>
    private static bool StartsByName(SeparatedSyntaxList<ArgumentSyntax> arguments) =>
        arguments.Count > 1 || arguments.FirstOrDefault()?.Expression is LiteralExpressionSyntax
            or InterpolatedStringExpressionSyntax;

    /// <summary>The name of what an assignment sets: a property in an initializer, or a member of an object.</summary>
    private static string? SetName(ExpressionSyntax left) => left switch
    {
        IdentifierNameSyntax name => name.Identifier.Text,
        MemberAccessExpressionSyntax access => access.Name.Identifier.Text,
        _ => null,
    };

    /// <summary>A type declaration's name, or none for a member that declares no type.</summary>
    private static string? NameOf(MemberDeclarationSyntax member) => member switch
    {
        BaseTypeDeclarationSyntax type => type.Identifier.Text,
        DelegateDeclarationSyntax type => type.Identifier.Text,
        _ => null,
    };

    /// <summary>A name as one plain string, with no space inside and no <c>global::</c> in front.</summary>
    private static string Plain(SyntaxNode name) =>
        string.Concat(name.ToString().Where(letter => !char.IsWhiteSpace(letter))).Replace("global::", "");

    /// <summary>The line a node starts on, counted from one.</summary>
    private static int LineOf(SyntaxNode node) =>
        node.SyntaxTree.GetLineSpan(node.Span).StartLinePosition.Line + 1;
}
