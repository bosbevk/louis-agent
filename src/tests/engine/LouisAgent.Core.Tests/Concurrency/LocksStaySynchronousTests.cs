using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LouisAgent.Core.Tests.Concurrency;

/// <summary>
/// A lock guards synchronous work only, so it sits only in a synchronous method: a step of an async method that needs
/// the lock is a small synchronous method of its own. Then no await can come between taking a lock and letting it go,
/// and the .NET Lock type's rule against async methods never bites. Work that must await while it is guarded takes a
/// SemaphoreSlim of one with WaitAsync instead.
/// </summary>
/// <seealso href="https://learn.microsoft.com/dotnet/standard/asynchronous-programming-patterns/async-coordination-primitives-advanced">Async coordination primitives</seealso>
/// <seealso href="https://learn.microsoft.com/dotnet/csharp/language-reference/proposals/csharp-13.0/lock-object">The Lock object, C# 13</seealso>
public class LocksStaySynchronousTests
{
    /// <summary>Every folder of our own C#: the framework, its packs and the demos.</summary>
    private static readonly string[] Roots = ["src", "packs", "demos"];

    /// <summary>What the test says when it finds one.</summary>
    private const string Hint = """
        a lock sits only in a synchronous method: move the locked step into a small synchronous method of its own, or,
        when the guarded work awaits, take a SemaphoreSlim(1, 1) with WaitAsync (.claude/rules/csharp-locks.md)
        """;

    /// <summary>No lock statement sits in an async method, local function or lambda anywhere in our code.</summary>
    [Test]
    public void NoLock_SitsInAnAsyncMethod()
    {
        var found = Roots.SelectMany(ProjectSources.Of)
            .SelectMany(source => LocksInAsyncCode(source.Text, source.Path))
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.That(found, Is.Empty, Hint);
    }

    /// <summary>
    /// It finds a lock in an async method, an async lambda or an async local function, and leaves one in a synchronous
    /// lambda inside an async method, or in a synchronous method, alone.
    /// </summary>
    [Test]
    public void TheReader_FindsALockInAsyncCode_NotInSynchronousCode()
    {
        const string source = """
            class Sample
            {
                async Task Bad() { lock (this) { } await Task.Yield(); }
                async Task Fine() { Action step = () => { lock (this) { } }; step(); await Task.Yield(); }
                void AlsoFine() { lock (this) { } }
                void AsyncLambda() { Func<Task> step = async () => { lock (this) { } await Task.Yield(); }; }
                void AsyncLocal() { async Task Step() { lock (this) { } await Task.Yield(); } }
            }
            """;

        Assert.That(LocksInAsyncCode(source, "Sample.cs"),
            Is.EqualTo(new[] { "Sample.cs:3", "Sample.cs:6", "Sample.cs:7" }));
    }

    /// <summary>Each lock in the file whose nearest enclosing method, local function or lambda is async.</summary>
    private static IEnumerable<string> LocksInAsyncCode(string source, string where) =>
        CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes().OfType<LockStatementSyntax>()
            .Where(InAsyncCode)
            .Select(found => $"{where}:{found.GetLocation().GetLineSpan().StartLinePosition.Line + 1}");

    /// <summary>Whether the nearest method, local function or lambda around the lock is async.</summary>
    private static bool InAsyncCode(SyntaxNode found) =>
        found.Ancestors().FirstOrDefault(IsABody) switch
        {
            MethodDeclarationSyntax method => method.Modifiers.Any(SyntaxKind.AsyncKeyword),
            LocalFunctionStatementSyntax local => local.Modifiers.Any(SyntaxKind.AsyncKeyword),
            AnonymousFunctionExpressionSyntax lambda => lambda.AsyncKeyword.IsKind(SyntaxKind.AsyncKeyword),
            _ => false
        };

    /// <summary>A body a lock can sit in: a method, a local function, a lambda, or an accessor.</summary>
    private static bool IsABody(SyntaxNode node) =>
        node is MethodDeclarationSyntax or LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax
            or AccessorDeclarationSyntax or ConstructorDeclarationSyntax;
}
