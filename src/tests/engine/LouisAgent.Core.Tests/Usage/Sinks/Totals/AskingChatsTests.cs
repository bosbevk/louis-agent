using System.Runtime.CompilerServices;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Sinks.Totals;

namespace LouisAgent.Core.Tests.Usage.Sinks.Totals;

/// <summary>What is kept of each chat to know who asked whom: a few names, never its ledger lines.</summary>
public class AskingChatsTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    /// <summary>A chat is still found by the subagent it asked once its own line is gone from memory.</summary>
    [Test]
    public void AChat_IsKeptWithoutItsLedgerLine()
    {
        var asking = new AskingChats();
        var line = KeepALineNobodyHolds(asking);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        var chain = asking.ChainOf(LineOf("child", parent: "chat#1"));
        Assert.Multiple(() =>
        {
            Assert.That(chain.Select(chat => chat.Session), Is.EqualTo(new[] { "child", "chat" }));
            Assert.That(line.IsAlive, Is.False, "the whole line is kept");
        });
    }

    /// <summary>Has a chat's line read in a method of its own, so no local of the test keeps it alive.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference KeepALineNobodyHolds(AskingChats asking)
    {
        var line = LineOf("chat", parent: null);
        asking.ChainOf(line);
        return new WeakReference(line);
    }

    /// <summary>A line of this chat, asked for by that turn.</summary>
    private static UsageRecord LineOf(string session, string? parent) =>
        new(Now, 1, UsagePurpose.Turn, "api", session, 1, null, "run-1", "open-door", "claude-haiku-5-5",
            new UsageTokens(10, null, null, 5, null), 1, "stop", Parent: parent);
}
