using LouisAgent.Abstractions.Tools.Outcomes;

namespace LouisAgent.Core.Tests.Abstractions.Tools.Outcomes;

/// <summary>
/// The code that cuts an effect off says its outcome is unknown, and whoever watches the call hears it, however deep
/// in the call it was said.
/// </summary>
public class EffectOutcomeTests
{
    /// <summary>A report made after an await, on another thread, reaches the watcher that began above it.</summary>
    [Test]
    public async Task AReportFromDeepInTheCall_ReachesItsWatcher()
    {
        using var effect = EffectOutcome.Watch();

        await Task.Run(async () =>
        {
            await Task.Yield();
            EffectOutcome.ReportUnknown();
        });

        Assert.That(effect.IsUnknown, Is.True);
    }

    /// <summary>A report reaches only the innermost watcher, and the one before hears again once that ends.</summary>
    [Test]
    public void AWatcherInsideAnother_HearsAlone_UntilItEnds()
    {
        using var outer = EffectOutcome.Watch();
        using (var inner = EffectOutcome.Watch())
        {
            EffectOutcome.ReportUnknown();
            Assert.That((outer.IsUnknown, inner.IsUnknown), Is.EqualTo((false, true)));
        }

        EffectOutcome.ReportUnknown();

        Assert.That(outer.IsUnknown, Is.True);
    }

    /// <summary>With nobody watching, a report does nothing, and the next watcher starts without it.</summary>
    [Test]
    public void AReportNobodyWatches_DoesNothing()
    {
        Assert.That(EffectOutcome.ReportUnknown, Throws.Nothing);

        using var next = EffectOutcome.Watch();
        Assert.That(next.IsUnknown, Is.False);
    }
}
