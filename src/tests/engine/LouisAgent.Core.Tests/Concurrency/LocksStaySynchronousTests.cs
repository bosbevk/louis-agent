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

    /// <summary>
    /// It finds the other ways of holding or waiting on a lock in async code, a Monitor taken, by any name, and a
    /// blocking Wait, and a lock in top-level statements that await, await foreach or await using; a Wait(0), a try
    /// that never waits, and a Monitor in a synchronous method are left alone.
    /// </summary>
    [Test]
    public void TheReader_FindsAMonitorABlockingWaitAndATopLevelLock()
    {
        const string methods = """
            class Sample
            {
                async Task Taken() { Monitor.Enter(this); await Task.Yield(); }
                async Task Tried() { Monitor.TryEnter(this); await Task.Yield(); }
                async Task Blocks() { _gate.Wait(); await Task.Yield(); }
                async Task Tries() { if (_gate.Wait(0)) { } await Task.Yield(); }
                void Fine() { Monitor.Enter(this); _gate.Wait(); }
                async Task Named() { System.Threading.Monitor.Enter(this); await Task.Yield(); }
                async Task Global() { global::System.Threading.Monitor.TryEnter(this); await Task.Yield(); }
            }
            """;
        const string topLevel = """
            var gate = new object();
            lock (gate) { }
            await Task.Yield();
            """;
        const string foreachAwaits = """
            lock (gate) { }
            await foreach (var item in Items()) { }
            """;
        const string usingAwaits = """
            lock (gate) { }
            await using var resource = Open();
            """;
        const string synchronous = """
            lock (gate) { }
            foreach (var item in Items()) { }
            """;

        Assert.Multiple(() =>
        {
            Assert.That(LocksInAsyncCode(methods, "Sample.cs"),
                Is.EqualTo(new[] { "Sample.cs:3", "Sample.cs:4", "Sample.cs:5", "Sample.cs:8", "Sample.cs:9" }));
            Assert.That(LocksInAsyncCode(topLevel, "Program.cs"), Is.EqualTo(new[] { "Program.cs:2" }));
            Assert.That(LocksInAsyncCode(foreachAwaits, "Program.cs"), Is.EqualTo(new[] { "Program.cs:1" }));
            Assert.That(LocksInAsyncCode(usingAwaits, "Program.cs"), Is.EqualTo(new[] { "Program.cs:1" }));
            Assert.That(LocksInAsyncCode(synchronous, "Program.cs"), Is.Empty);
        });
    }

    /// <summary>
    /// Each lock held or waited on in the file, a lock statement, a Monitor taken or a blocking Wait, whose nearest
    /// enclosing method, local function or lambda is async, or which sits in top-level statements that await.
    /// </summary>
    private static IEnumerable<string> LocksInAsyncCode(string source, string where) =>
        CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes()
            .Where(node => node is LockStatementSyntax || node is InvocationExpressionSyntax call && Holds(call))
            .Where(InAsyncCode)
            .Select(found => $"{where}:{found.GetLocation().GetLineSpan().StartLinePosition.Line + 1}");

    /// <summary>
    /// A call that takes a Monitor, or waits blocking: any Wait but Wait(0), a try that never waits. The reader sees
    /// names only, so a blocking Wait on a task counts too, which the rule wants in async code as well.
    /// </summary>
    private static bool Holds(InvocationExpressionSyntax call) =>
        call.Expression is MemberAccessExpressionSyntax member && member.Name.Identifier.Text switch
        {
            "Enter" or "TryEnter" => member.Expression is IdentifierNameSyntax { Identifier.Text: "Monitor" }
                or MemberAccessExpressionSyntax { Name.Identifier.Text: "Monitor" },
            "Wait" => call.ArgumentList.Arguments is not [{ Expression: LiteralExpressionSyntax { Token.Text: "0" } }],
            _ => false
        };

    /// <summary>
    /// Whether the nearest method, local function or lambda around it is async, or, with none, whether the
    /// file's top-level statements await.
    /// </summary>
    private static bool InAsyncCode(SyntaxNode found) =>
        found.Ancestors().FirstOrDefault(IsABody) switch
        {
            MethodDeclarationSyntax method => method.Modifiers.Any(SyntaxKind.AsyncKeyword),
            LocalFunctionStatementSyntax local => local.Modifiers.Any(SyntaxKind.AsyncKeyword),
            AnonymousFunctionExpressionSyntax lambda => lambda.AsyncKeyword.IsKind(SyntaxKind.AsyncKeyword),
            null => found.Ancestors().OfType<GlobalStatementSyntax>().Any() && TopLevelAwaits(found.SyntaxTree),
            _ => false
        };

    /// <summary>
    /// Whether the file's top-level statements await outside any lambda or local function: an await, an await
    /// foreach or an await using each makes the program's entry async.
    /// </summary>
    private static bool TopLevelAwaits(SyntaxTree tree) =>
        tree.GetRoot().DescendantTokens().Where(token => token.IsKind(SyntaxKind.AwaitKeyword))
            .Any(awaiting => awaiting.Parent!.AncestorsAndSelf().FirstOrDefault(IsABody) is null);

    /// <summary>A body a lock can sit in: a method, a local function, a lambda, or an accessor.</summary>
    private static bool IsABody(SyntaxNode node) =>
        node is MethodDeclarationSyntax or LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax
            or AccessorDeclarationSyntax or ConstructorDeclarationSyntax;
}
