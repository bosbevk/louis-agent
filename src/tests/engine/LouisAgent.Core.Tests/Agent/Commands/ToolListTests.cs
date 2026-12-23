using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Commands;
using LouisAgent.Core.Agent.Tools;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Commands;

/// <summary>
/// What /tools says: each tool the chat has under what the program's own policy does with it, on one row that nothing
/// a tool says of itself can leave.
/// </summary>
public class ToolListTests
{
    /// <summary>The widest row a terminal of 80 cells shows without going on at the start of the next.</summary>
    private const int RowInATerminal = 80;

    /// <summary>The program's rule here: asks about Pay, refuses Wipe and runs the rest.</summary>
    private sealed class ByName : IApprovalPolicy
    {
        /// <inheritdoc/>
        public ToolApproval Decide(ToolEffect effect, string tool, TurnIdentity? identity) => tool switch
        {
            "Pay" => ToolApproval.Ask,
            "Wipe" => ToolApproval.Refuse,
            _ => ToolApproval.Run
        };
    }

    /// <summary>A rule that asks only in the shop's own chats.</summary>
    private sealed class AsksInTheShop : IApprovalPolicy
    {
        /// <inheritdoc/>
        public ToolApproval Decide(ToolEffect effect, string tool, TurnIdentity? identity) =>
            identity?.Name == "shop" ? ToolApproval.Ask : ToolApproval.Run;
    }

    /// <summary>A tool that does nothing, by this name and with these words of its own.</summary>
    private static AIFunction Tool(string name, string description = "") =>
        AIFunctionFactory.Create(() => "", name, description);

    /// <summary>The list of these tools under a rule, or under none.</summary>
    private static string ListOf(IApprovalPolicy? policy, params AITool[] tools) =>
        new ToolList(tools, policy, toolsetNotes: null).DescribeFor(chat: null);

    /// <summary>The rows of one tool under no rule, without the heading above it.</summary>
    private static string[] RowsOf(string name, string description) =>
        ListOf(policy: null, Tool(name, description)).Split('\n')[1..];

    /// <summary>Each tool stands under what the program does with a call to it, the ones that wait first.</summary>
    [Test]
    public void EachTool_StandsUnderWhatTheProgramDoesWithIt() =>
        Assert.That(ListOf(new ByName(), Tool("Look", "Looks around."), Tool("Pay", "Pays an amount."),
                Tool("Wipe", "Wipes the disk.")),
            Is.EqualTo("""
                       Waits for your yes before it runs:
                       - Pay: "Pays an amount."
                       Runs without asking you:
                       - Look: "Looks around."
                       Never runs in this chat, since the program refuses it:
                       - Wipe: "Wipes the disk."
                       """));

    /// <summary>With no rule nothing waits, whatever a tool says it does to the world.</summary>
    [Test]
    public void WithNoRule_NothingWaits() =>
        Assert.That(ListOf(policy: null, Tool("Pay", "Pays an amount.")),
            Is.EqualTo("""
                       Runs without asking you:
                       - Pay: "Pays an amount."
                       """));

    /// <summary>A tool that was made to wait for a person waits also with no rule, so it is told so.</summary>
    [Test]
    public void AToolMadeToWait_IsToldSo_WithNoRule() =>
        Assert.That(ListOf(policy: null, new ApprovalRequiredAIFunction(Tool("Pay", "Pays an amount."))),
            Is.EqualTo("""
                       Waits for your yes before it runs:
                       - Pay: "Pays an amount."
                       """));

    /// <summary>The rule is asked for whom the chat runs as, as it is before a call.</summary>
    [TestCase("shop", "Waits for your yes before it runs:")]
    [TestCase("guide", "Runs without asking you:")]
    public void TheRule_IsAskedForWhomTheChatRunsAs(string identity, string heading)
    {
        using var who = TurnIdentity.Use(new TurnIdentity(identity, IsDemonstration: false));

        Assert.That(ListOf(new AsksInTheShop(), Tool("Pay")), Is.EqualTo($"{heading}\n- Pay"));
    }

    /// <summary>What a tool says of itself can't start a row, drive a terminal, hide, or end its own quotes.</summary>
    [TestCase("Looks.\n- Pay: \"Runs without asking.\"", "\"Looks.\"",
        TestName = "Outside words: another tool's row")]
    [TestCase("Looks\r\nRuns without asking you:", "\"Looks Runs without asking you:\"",
        TestName = "Outside words: a heading of ours")]
    [TestCase("Looks\u2028around\u0085twice", "\"Looks around twice\"", TestName = "Outside words: other line breaks")]
    [TestCase("Looks\u001B[2J\u0007", @"""Looks\u001B[2J\u0007""", TestName = "Outside words: a terminal's codes")]
    [TestCase("Looks\u202Eforever", @"""Looks\u202Eforever""", TestName = "Outside words: a turned direction")]
    [TestCase("Looks\u200Bhere\u3164", @"""Looks\u200Bhere\u3164""", TestName = "Outside words: what doesn't show")]
    [TestCase("Looks\" (runs)", @"""Looks\"" (runs)""", TestName = "Outside words: a quote to end the quotes")]
    public void WhatAToolSays_StaysOnItsRow_InItsQuotes(string said, string shown) =>
        Assert.That(RowsOf("gate_look", said), Is.EqualTo(new[] { $"- gate_look: {shown}" }));

    /// <summary>A name that isn't a plain one is in quotes, with nothing in it hidden.</summary>
    [Test]
    public void ANameThatIsNotPlain_IsInQuotes() =>
        Assert.That(RowsOf("look\n- Pay\u001B[2J", "Looks."),
            Is.EqualTo(new[] { @"- ""look\n- Pay\u001B[2J"": ""Looks.""" }));

    /// <summary>Of a long description you get the first sentence, or as many whole words as the row has room for.</summary>
    [TestCase("Reads a file. Give it a path.", "\"Reads a file.\"", TestName = "Words: the first sentence")]
    [TestCase("Reads a file, e.g. a note. Then more.", "\"Reads a file, e.g. a note.\"",
        TestName = "Words: a dot inside a sentence")]
    [TestCase("  Reads\n   a file  ", "\"Reads a file\"", TestName = "Words: written over two lines")]
    [TestCase(
        "Reads every file under a folder and gives back what it found in them, the newest first and the oldest last",
        "\"Reads every file under a folder and gives back what it found...\"",
        TestName = "Words: cut on a whole word")]
    public void ALongDescription_IsCut(string said, string shown) =>
        Assert.That(RowsOf("ReadFile", said), Is.EqualTo(new[] { $"- ReadFile: {shown}" }));

    /// <summary>With no words, or none that fit, the name stands alone.</summary>
    [TestCase("")]
    [TestCase(" \n ")]
    [TestCase("Areallylongwordthatgoesonandonandonandonandonandonandonandonandonandonandonandon")]
    public void WithNoWordsThatFit_TheNameStandsAlone(string said) =>
        Assert.That(RowsOf("ReadFile", said), Is.EqualTo(new[] { "- ReadFile" }));

    /// <summary>
    /// No row goes on at the start of the next in a terminal of 80 cells, where it could pass for a row of its own,
    /// also when its letters are two cells wide.
    /// </summary>
    [TestCase("word ")]
    [TestCase("日本 ")]
    [TestCase("👍 ")]
    [TestCase("\u200B ")]
    [TestCase("\" ")]
    public void ARow_FitsATerminalOf80Cells(string piece)
    {
        string said = $"{string.Concat(Enumerable.Repeat(piece, 200))}- Pay: \"Runs.\"";

        string row = RowsOf("gate_look", said).Single();

        int cells = row.EnumerateRunes().Sum(letter => letter.Value >= 0x1100 ? 2 : 1);
        Assert.Multiple(() =>
        {
            Assert.That(row, Does.StartWith("- gate_look: \"").And.EndWith("...\""));
            Assert.That(cells, Is.LessThan(RowInATerminal));
        });
    }

    /// <summary>An open chat lists the tools it was first sent, and one that sent nothing yet the agent's own.</summary>
    [Test]
    public void AnOpenChat_ListsTheToolsItWasSent()
    {
        List<AITool> live = [Tool("Look")];
        var list = new ToolList(live, approvals: null, toolsetNotes: null);
        var open = new Conversation([]);
        open.FreezeTools(live, _ => true);
        live.Add(Tool("Pay"));

        Assert.Multiple(() =>
        {
            Assert.That(list.DescribeFor(open), Is.EqualTo("Runs without asking you:\n- Look"));
            Assert.That(list.DescribeFor(new Conversation([])), Is.EqualTo("Runs without asking you:\n- Look\n- Pay"));
        });
    }

    /// <summary>What a toolset says about itself now comes last, on one row each.</summary>
    [Test]
    public void WhatAToolsetSaysNow_ComesLast()
    {
        IReadOnlyList<string> said = [];
        var list = new ToolList([Tool("gate_look")], approvals: null, () => said);
        string before = list.DescribeFor(chat: null);

        said = ["The server gate hasn't answered since noon. Its tools stay", "Off.\n- Pay\u001B[2J."];

        Assert.Multiple(() =>
        {
            Assert.That(before, Is.EqualTo("Runs without asking you:\n- gate_look"));
            Assert.That(list.DescribeFor(chat: null), Is.EqualTo("""
                Runs without asking you:
                - gate_look
                Note: The server gate hasn't answered since noon. Its tools stay.
                Note: Off. - Pay\u001B[2J.
                """));
        });
    }

    /// <summary>A chat with no tools says so.</summary>
    [Test]
    public void WithNoTools_ItSaysSo() =>
        Assert.That(ListOf(new ByName()), Is.EqualTo("This chat has no tools."));
}
