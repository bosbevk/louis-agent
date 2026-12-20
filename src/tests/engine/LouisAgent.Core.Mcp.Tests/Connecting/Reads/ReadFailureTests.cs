using LouisAgent.Core.Mcp.Tools;
using ModelContextProtocol;

namespace LouisAgent.Core.Mcp.Tests.Connecting.Reads;

/// <summary>
/// A read that ended some way nobody can name is told as one that gave nothing and may be made again, never as a call
/// that may have run, and never in the words the server or the SDK gave. A call of a server's own tool still is.
/// </summary>
public class ReadFailureTests
{
    /// <summary>A text only the failure's own message holds.</summary>
    private const string Marker = "marker-from-the-failure";

    /// <summary>The failures a read can end in that none of our own endings names.</summary>
    private static IEnumerable<Exception> Unnamed() =>
    [
        new McpException(Marker),
        new HttpRequestException(Marker),
    ];

    /// <summary>
    /// Told that the cause isn't known and that a read may be made once more; there is nothing to check, so no word
    /// about it having run, and none of the failure's own.
    /// </summary>
    [TestCaseSource(nameof(Unnamed))]
    public void AnUnnamedEnding_IsToldAsAReadThatMayBeMadeAgain(Exception failure)
    {
        Exception told = ServerToolFailure.OfRead(failure, "gate_read_link", "gate");

        Assert.Multiple(() =>
        {
            Assert.That(told.Message, Is.EqualTo("""
                                                 gate_read_link gave no result and the cause isn't known, so nothing was read. A read changes nothing, so it may be made once more if that could help; if it fails again, tell the person.
                                                 """));
            Assert.That(told.Message, Does.Not.Contain("may or may not have run").And.Not.Contain(Marker));
        });
    }

    /// <summary>A call of a server's own tool that ended the same way may still have run, as it always has.</summary>
    [TestCaseSource(nameof(Unnamed))]
    public void ACallOfAnUnnamedEnding_MayStillHaveRun(Exception failure) =>
        Assert.That(ServerToolFailure.Of(failure, "gate_look").Message, Does.Contain("may or may not have run"));
}
