using LouisAgent.Web.Chats.Approvals;

namespace LouisAgent.Web.Tests.Chats.Approvals;

/// <summary>
/// While a turn keeps the API busy, the chat waits a second before it asks again, then twice as long each time up to
/// ten seconds, and stops after two minutes.
/// </summary>
public class BusyBackoffTests
{
    /// <summary>The waits go one, two, four, eight, then ten seconds, and stay at ten.</summary>
    [Test]
    public void TheWaits_Double_UpToTenSeconds()
    {
        var waits = new List<double>();
        var backoff = BusyBackoff.First;
        for (int ask = 0; ask < 7; ask++)
        {
            waits.Add(backoff.Wait.TotalSeconds);
            backoff = backoff.Next();
        }

        Assert.That(waits, Is.EqualTo(new double[] { 1, 2, 4, 8, 10, 10, 10 }));
    }

    /// <summary>The chat stops asking after two minutes.</summary>
    [Test]
    public void TheChat_GivesUpAfterTwoMinutes() =>
        Assert.That(BusyBackoff.GiveUpAfter, Is.EqualTo(TimeSpan.FromMinutes(2)));
}
