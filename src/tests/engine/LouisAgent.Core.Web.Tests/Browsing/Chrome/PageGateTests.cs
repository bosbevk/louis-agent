using LouisAgent.Core.Web.Browsing.Chrome;

namespace LouisAgent.Core.Web.Tests.Browsing.Chrome;

/// <summary>
/// The page cap is one gate for the whole process: every browser given the same cap waits on the same gate, of that
/// size, never an allowance of its own.
/// </summary>
public class PageGateTests
{
    /// <summary>Two asks for one cap get the one gate, as many pages wide as the cap.</summary>
    [Test]
    public void OneCap_IsOneGate_OfItsSize()
    {
        var first = PageGate.For(3);
        var second = PageGate.For(3);

        Assert.That((ReferenceEquals(first, second), first.CurrentCount), Is.EqualTo((true, 3)));
    }

    /// <summary>A browser's pages count against the gate every other browser with that cap waits on.</summary>
    [Test]
    public async Task APageTakenByOneBrowser_IsTakenForEveryOther()
    {
        var gate = PageGate.For(1);
        await gate.WaitAsync();
        try
        {
            Assert.That(PageGate.For(1).Wait(0), Is.False, "the one page is in use");
        }
        finally
        {
            gate.Release();
        }
    }
}
