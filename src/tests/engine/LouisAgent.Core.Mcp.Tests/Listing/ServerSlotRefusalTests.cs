using LouisAgent.Core.Mcp.Tests.Servers;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Listing;

/// <summary>
/// A refused list says what a person can do about it: the key and the hash to copy there, or the key and the tools
/// that aren't there once. It never says the server's address or a word of the server's.
/// </summary>
public class ServerSlotRefusalTests
{
    /// <summary>The key a person sets the hash under.</summary>
    private const string HashKey = "McpServers:Servers:gate:Hash";

    /// <summary>The key a person names the tools under.</summary>
    private const string ToolsKey = "McpServers:Servers:gate:Tools";

    /// <summary>What follows the names of tools the server's list doesn't give.</summary>
    private const string NotListedEnding =
        "which the server gate doesn't list, or lists in a way MCP has a client leave out";

    /// <summary>With no hash set, it names the key and the hash to copy.</summary>
    [Test]
    public async Task NoHash_IsRefused_WithTheKeyAndTheHash()
    {
        await using var gate = new TestSlot(hash: null);

        gate.Take(TestSlot.RightList);

        AssertOff(gate);
        Assert.That(gate.Words, Does.StartWith($"{HashKey} isn't set").And.Contain($" to {TestSlot.RightHash} "));
    }

    /// <summary>With another hash set, whatever it is, it names the key and the hash to copy.</summary>
    [TestCase("later")]
    [TestCase("0000000000000000000000000000000000000000000000000000000000000000")]
    public async Task AWrongHash_IsRefused_WithTheKeyAndTheHash(string hash)
    {
        await using var gate = new TestSlot(hash);

        gate.Take(TestSlot.RightList);

        AssertOff(gate);
        Assert.That(gate.Words, Does.Contain($"aren't the ones {HashKey} was set for")
            .And.Contain($" to {TestSlot.RightHash} "));
    }

    /// <summary>The hash it says to copy is the one it takes.</summary>
    [Test]
    public async Task TheHashItSays_IsTheOneItTakes()
    {
        await using var gate = new TestSlot(hash: null);
        gate.Take(TestSlot.RightList);
        string? said = gate.Words?.Split(' ').SingleOrDefault(word => word.Length == TestSlot.RightHash.Length);
        Assert.That(said, Is.Not.Null);

        await using var started = new TestSlot($" {said.ToUpperInvariant()} ");
        started.Take(TestSlot.RightList);

        Assert.That(started.Slot.Reason, Is.Null);
    }

    /// <summary>
    /// A named tool that isn't listed is named with its key, all of them at once. No hash is offered, set or not,
    /// since one over half the tools would be copied for nothing.
    /// </summary>
    [TestCase(null)]
    [TestCase("later")]
    public async Task AMissingTool_IsRefused_WithItsName_AndNoHash(string? hash)
    {
        await using var gate = new TestSlot(hash);
        await using var bare = new TestSlot(hash);

        gate.Take([TestSlot.Named("look"), TestSlot.Named("Turn")]);
        bare.Take([]);

        AssertOff(gate);
        Assert.Multiple(() =>
        {
            Assert.That(gate.Words, Is.EqualTo($"{ToolsKey} names turn, {NotListedEnding}"));
            Assert.That(bare.Words, Is.EqualTo($"{ToolsKey} names turn, look, {NotListedEnding}"));
        });
    }

    /// <summary>
    /// A named tool that is listed twice is refused, the same words twice too, since which one a call reaches is
    /// the server's to say.
    /// </summary>
    [Test]
    public async Task AToolListedTwice_IsRefused_WithItsName()
    {
        IReadOnlyList<Tool> doubled = [.. TestSlot.RightList, TestSlot.Named("look")];
        await using var gate = new TestSlot(TestSlot.HashOf(doubled));

        gate.Take(doubled);

        AssertOff(gate);
        Assert.That(gate.Words, Does.StartWith($"{ToolsKey} names look, which the server gate lists more than once"));
    }

    /// <summary>A tool nobody named may be listed as often as the server likes.</summary>
    [Test]
    public async Task AToolNobodyNamed_ListedTwice_IsNoMatter()
    {
        await using var gate = new TestSlot(TestSlot.RightHash);

        gate.Take([TestSlot.Named("open"), .. TestSlot.RightList]);

        Assert.That(gate.Slot.Reason, Is.Null);
        Assert.That(gate.Tools, Is.EqualTo(new[] { "gate_turn", "gate_look" }));
    }

    /// <summary>Whatever went wrong, the reason holds no address and no word of the server's.</summary>
    [TestCase("silent from the start")]
    [TestCase("silent after it was accepted")]
    [TestCase("no hash")]
    [TestCase("a wrong hash")]
    [TestCase("a missing tool")]
    [TestCase("a tool listed twice")]
    public async Task NoReason_HoldsTheAddressOrAWordOfTheServers(string trouble)
    {
        await using TestSlot gate = SlotIn(trouble);

        Assert.That(gate.Words, Is.Not.Null.And.Not.Contain(TestSlot.Host).And.Not.Contain(TestSlot.ServersWord));
    }

    /// <summary>A slot in this trouble, each a way it comes to have something to say.</summary>
    private static TestSlot SlotIn(string trouble)
    {
        string? hash = trouble switch
        {
            "silent after it was accepted" => TestSlot.RightHash,
            "a wrong hash" => "later",
            _ => null,
        };
        var gate = new TestSlot(hash);
        if (trouble is "silent after it was accepted" or "no hash" or "a wrong hash") gate.Take(TestSlot.RightList);
        if (trouble is "a missing tool") gate.Take([TestSlot.Named(TestSlot.ServersWord)]);
        if (trouble is "a tool listed twice") gate.Take([.. TestSlot.RightList, .. TestSlot.OtherList]);
        if (trouble.StartsWith("silent", StringComparison.Ordinal)) gate.Miss();
        return gate;
    }

    /// <summary>It is off, and hands over nothing, since it never accepted anything.</summary>
    private static void AssertOff(TestSlot gate) =>
        Assert.Multiple(() =>
        {
            Assert.That(gate.Slot.Reason?.IsOff, Is.True);
            Assert.That(gate.Tools, Is.Empty);
        });
}
