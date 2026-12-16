using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using LouisAgent.Core.Tests.Ratchets;

namespace LouisAgent.Core.Tests.Waiting;

/// <summary>
/// A test never retries an assertion with bUnit's <c>WaitForAssertion</c> or <c>WaitForAssertionAsync</c>: NUnit
/// keeps a failed assert on the test even when a later try passes, so the retry cannot save it. A file that still
/// does is on the list.
/// </summary>
/// <remarks>
/// A ratchet, as <see cref="Comments.CommentsSayWhatIsTests"/> is: the files that still call either are listed in
/// <c>WaitForAssertion.pending.txt</c>; a new one fails, and a listed one that no longer calls either fails too, so
/// the list can only shrink. A file leaves the list when it is next touched. To make the list again, empty it and
/// run the test: its failure names every file to list.
/// </remarks>
public class WaitForAssertionTests
{
    /// <summary>The names of bUnit's retry, the blocking one and the awaited one.</summary>
    private static readonly string[] RetryNames = ["WaitForAssertion", "WaitForAssertionAsync"];

    /// <summary>The list of files that still call either, beside this test.</summary>
    private static readonly string PendingFile = Path.Combine(TestPaths.RepoRoot,
        "src/tests/engine/LouisAgent.Core.Tests/Waiting/WaitForAssertion.pending.txt");

    /// <summary>What a failing file is told to do instead.</summary>
    private const string WhatToDo =
        """
        NUnit keeps a failed assert on the test even when a later try passes, so the retry cannot help: await the
        press (ClickAsync, ChangeAsync) if that is enough, otherwise wait for the state, then assert once
        """;

    /// <summary>No file calls it, unless it is still on the list, and none stays on the list once it stops.</summary>
    [Test]
    public void NoFile_CallsWaitForAssertion_UnlessStillPending()
    {
        var pending = RatchetList.From(PendingFile);
        var calling = FilesCalling();

        Assert.Multiple(() =>
        {
            Assert.That(pending.FindUnlisted(calling), Is.Empty, WhatToDo);
            Assert.That(string.Join('\n', pending.FindStale(calling)), Is.Empty,
                "no longer calls WaitForAssertion or WaitForAssertionAsync: take it off the list");
        });
    }

    /// <summary>A call is found with or without a receiver, a type argument or a named delegate.</summary>
    [TestCase("void T() { cut.WaitForAssertion(() => Assert.That(1, Is.EqualTo(1))); }")]
    [TestCase("void T() { WaitForAssertion(() => Check()); }")]
    [TestCase("void T() { cut.WaitForAssertion<int>(Check); }")]
    [TestCase("void T() { WaitForAssertion<string>(Check, TimeSpan.Zero); }")]
    [TestCase("void T() { cut?.WaitForAssertion(Check); }")]
    [TestCase("async Task T() { await cut.WaitForAssertionAsync(() => Check()); }")]
    [TestCase("async Task T() { await WaitForAssertionAsync(Check); }")]
    public void ACall_IsFound_WhateverItsShape(string source) =>
        Assert.That(Calls(source), Is.True);

    /// <summary>A comment, a string and a longer name that merely contain the word are not a call.</summary>
    [TestCase("// cut.WaitForAssertion(Check);\nvoid T() { }")]
    [TestCase("/// <c>WaitForAssertion(Check)</c>\nvoid T() { }")]
    [TestCase("const string Text = \"cut.WaitForAssertion(Check)\";")]
    [TestCase("void T() { cut.WaitForAssertionLater(Check); }")]
    [TestCase("void T() { var name = nameof(WaitForAssertion); }")]
    [TestCase("void T() { cut.WaitForAssertionAsyncLater(Check); }")]
    public void ACommentAStringOrAnotherName_IsNotACall(string source) =>
        Assert.That(Calls(source), Is.False);

    /// <summary>
    /// Whether the source has a call named <c>WaitForAssertion</c> or <c>WaitForAssertionAsync</c>, read by the C#
    /// parser.
    /// </summary>
    private static bool Calls(string text) =>
        CSharpSyntaxTree.ParseText(text).GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Any(call => RetryNames.Contains(NameCalled(call.Expression)));

    /// <summary>The name a call goes by, with or without a receiver and type arguments.</summary>
    private static string NameCalled(ExpressionSyntax expression) =>
        expression switch
        {
            MemberAccessExpressionSyntax access => NameCalled(access.Name),
            MemberBindingExpressionSyntax binding => NameCalled(binding.Name),
            GenericNameSyntax generic => generic.Identifier.Text,
            IdentifierNameSyntax identifier => identifier.Identifier.Text,
            _ => ""
        };

    /// <summary>Every C# file in the repo that calls it, repo-relative.</summary>
    private static HashSet<string> FilesCalling() =>
        [.. ProjectSources.Of("").Where(source => Calls(source.Text)).Select(source => source.Path)];
}
