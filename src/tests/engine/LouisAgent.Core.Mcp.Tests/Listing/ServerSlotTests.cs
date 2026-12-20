using System.Globalization;
using LouisAgent.Abstractions.Packs.Toolsets;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Agent.Tools.Origins;
using LouisAgent.Core.Mcp.Tests.Servers;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Listing;

/// <summary>
/// The slot says what the last list said: not answered, refused, accepted, or accepted and silent. Once it accepted
/// tools it hands those over whatever came after, and a reader never finds it between two states.
/// </summary>
public class ServerSlotTests
{
    /// <summary>The two tools it hands over, in the order the settings name them.</summary>
    private static readonly string[] Accepted = ["gate_turn", "gate_look"];

    /// <summary>Until a list came it is off, and says it is asked again, missed or not.</summary>
    [TestCase(0)]
    [TestCase(2)]
    public async Task BeforeAnyAnswer_ItIsOff_AndSaysSo(int misses)
    {
        await using var gate = new TestSlot(TestSlot.RightHash);

        for (int miss = 0; miss < misses; miss++) gate.Miss();

        Assert.Multiple(() =>
        {
            Assert.That(gate.Slot.Reason?.IsOff, Is.True);
            Assert.That(gate.Words, Does.Contain("gate").And.Contain("hasn't answered since this host started")
                .And.Contain("asked again"));
            Assert.That(gate.Tools, Is.Empty);
        });
    }

    /// <summary>The right list gives the named tools, in the settings' order, and nothing to say.</summary>
    [Test]
    public async Task TheRightList_GivesTheNamedToolsAndNoOther()
    {
        await using var gate = new TestSlot(TestSlot.RightHash);

        gate.Take(TestSlot.RightList);

        Assert.Multiple(() =>
        {
            Assert.That(gate.Slot.Reason, Is.Null);
            Assert.That(gate.Tools, Is.EqualTo(Accepted));
        });
    }

    /// <summary>A server's word that a tool only reads counts when the settings trust it, and not otherwise.</summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task AToolThatOnlyReads_IsBelieved_OnlyFromATrustedServer(bool trusted)
    {
        Tool look = TestSlot.Named("look");
        look.Annotations = new ToolAnnotations { ReadOnlyHint = true };
        IReadOnlyList<Tool> list = [look, TestSlot.Named("turn")];
        await using var gate = new TestSlot(TestSlot.HashOf(list), trusted);

        gate.Take(list);

        IEnumerable<string> effects = gate.Slot.Tools
            .Where(tool => tool.AdditionalProperties.ContainsKey(ToolEffect.Key)).Select(tool => tool.Name);
        Assert.Multiple(() =>
        {
            Assert.That(gate.Tools, Is.EqualTo(Accepted));
            Assert.That(effects, Is.EqualTo(trusted ? new[] { "gate_look" } : []));
        });
    }

    /// <summary>
    /// A server whose settings say it reads links gives its read tool after the named ones, marked as the server's, and
    /// a read's effect only when the settings trust the server.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task AServerThatReadsLinks_GivesItsReader_AfterItsTools(bool trusted)
    {
        await using var gate = new TestSlot(TestSlot.RightHash, trusted, readsLinks: true);

        gate.Take(TestSlot.RightList);

        AIFunction reader = gate.Slot.Tools[^1];
        Assert.Multiple(() =>
        {
            Assert.That(gate.Tools, Is.EqualTo(Accepted.Append("gate_read_link")));
            Assert.That(ToolOrigin.Of(reader), Is.EqualTo(new ToolOrigin("gate")));
            Assert.That(reader.AdditionalProperties.ContainsKey(ToolEffect.Key), Is.EqualTo(trusted));
        });
    }

    /// <summary>
    /// What was accepted stays what was accepted, whatever becomes of the settings while the host runs.
    /// </summary>
    [Test]
    public async Task SettingsThatChangeLater_ChangeNothing()
    {
        await using var gate = new TestSlot(TestSlot.RightHash);

        gate.Settings.Hash = null;
        gate.Settings.Tools.Add("open");
        gate.Take(TestSlot.RightList);

        Assert.Multiple(() =>
        {
            Assert.That(gate.Slot.Reason, Is.Null);
            Assert.That(gate.Tools, Is.EqualTo(Accepted));
        });
    }

    /// <summary>
    /// Silent after it was accepted, it keeps its tools and isn't off, and says since when: its last list, in UTC,
    /// however long it stays silent and whatever calendar the machine keeps.
    /// </summary>
    [TestCase("")]
    [TestCase("ar-SA")]
    public async Task SilentAfterItWasAccepted_ItKeepsItsTools_AndSaysSinceWhen(string culture)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        await using var gate = new TestSlot(TestSlot.RightHash);
        gate.Take(TestSlot.RightList);
        gate.Clock.Advance(TimeSpan.FromMinutes(5));
        gate.Take(TestSlot.RightList);

        for (int miss = 0; miss < 2; miss++)
        {
            gate.Clock.Advance(TimeSpan.FromMinutes(5));
            gate.Miss();
        }

        Assert.Multiple(() =>
        {
            Assert.That(gate.Slot.Reason?.IsOff, Is.False);
            Assert.That(gate.Words, Does.Contain("gate").And.Contain("hasn't answered since 2026-12-17 08:35 UTC"));
            Assert.That(gate.Tools, Is.EqualTo(Accepted));
        });
    }

    /// <summary>Its next list clears the words.</summary>
    [Test]
    public async Task BackAfterASilence_ItHasNothingToSay()
    {
        await using var gate = new TestSlot(TestSlot.RightHash);
        gate.Take(TestSlot.RightList);
        gate.Miss();
        ToolsetReason? whileSilent = gate.Slot.Reason;

        gate.Take(TestSlot.RightList);

        Assert.Multiple(() =>
        {
            Assert.That(whileSilent?.IsOff, Is.False);
            Assert.That(gate.Slot.Reason, Is.Null);
            Assert.That(gate.Tools, Is.EqualTo(Accepted));
        });
    }

    /// <summary>A wrong list turns it off, and the right one after that turns it on.</summary>
    [Test]
    public async Task AWrongListThenTheRightOne_IsAccepted()
    {
        await using var gate = new TestSlot(TestSlot.RightHash);

        gate.Take(TestSlot.OtherList);
        ToolsetReason? before = gate.Slot.Reason;
        gate.Take(TestSlot.RightList);

        Assert.Multiple(() =>
        {
            Assert.That(before?.IsOff, Is.True);
            Assert.That(gate.Slot.Reason, Is.Null);
            Assert.That(gate.Tools, Is.EqualTo(Accepted));
        });
    }

    /// <summary>
    /// A list that changed after one was accepted turns it off, missed lists or not, and it still hands over the
    /// tools it accepted, in the words it accepted.
    /// </summary>
    [TestCase(0)]
    [TestCase(2)]
    public async Task AChangedList_TurnsItOff_AndItStillHandsOverWhatItAccepted(int misses)
    {
        await using var gate = new TestSlot(TestSlot.RightHash);
        gate.Take(TestSlot.RightList);

        gate.Take(TestSlot.OtherList);
        for (int miss = 0; miss < misses; miss++) gate.Miss();

        Assert.Multiple(() =>
        {
            Assert.That(gate.Slot.Reason?.IsOff, Is.True);
            Assert.That(gate.Words, Does.Contain(TestSlot.HashOf(TestSlot.OtherList)));
            Assert.That(gate.Tools, Is.EqualTo(Accepted));
            Assert.That(gate.Slot.Tools.Select(tool => tool.Description), Has.None.Contains("twice"));
        });
    }

    /// <summary>
    /// Many chats open while the lists come, go wrong and are missed: whoever reads that it isn't off then gets both
    /// tools, every time.
    /// </summary>
    [Test]
    public async Task ManyReaders_NeverFindItHalfChanged()
    {
        await using var gate = new TestSlot(TestSlot.RightHash);
        using var done = new CancellationTokenSource();
        Task<(int Opened, int Broken)>[] readers =
            [.. Enumerable.Range(0, 4).Select(_ => Task.Run(() => OpenChats(gate, done.Token)))];

        for (int round = 0; round < 3_000; round++)
        {
            gate.Take(TestSlot.RightList);
            gate.Miss();
            gate.Take(TestSlot.OtherList);
        }

        await done.CancelAsync();
        (int Opened, int Broken)[] chats = await Task.WhenAll(readers);

        Assert.Multiple(() =>
        {
            Assert.That(chats.Sum(reader => reader.Opened), Is.Positive, "or nothing was read while it was on");
            Assert.That(chats.Sum(reader => reader.Broken), Is.Zero);
        });
    }

    /// <summary>
    /// Opens chats as core does, the reason first, and counts them, and those among them that lack a tool.
    /// </summary>
    private static (int Opened, int Broken) OpenChats(TestSlot gate, CancellationToken done)
    {
        int opened = 0, broken = 0;
        while (!done.IsCancellationRequested)
        {
            if (gate.Slot.Reason is { IsOff: true }) continue;

            opened++;
            IReadOnlyList<AIFunction> tools = gate.Slot.Tools;
            if (tools.Count != Accepted.Length) broken++;
        }

        return (opened, broken);
    }
}
