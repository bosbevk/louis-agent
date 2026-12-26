using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Budgets.Check;
using LouisAgent.Api.Budgets.Messages;
using LouisAgent.Api.Budgets.Store;
using LouisAgent.Core.Pricing.Prices;
using LouisAgent.Core.Usage.Sinks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Api.Budgets.Tests;

/// <summary>
/// A host that keeps no ledger warns once in its log as it maps the budgets' routes that its budgets stop nothing,
/// naming the settings that turn the ledger on; a host that counts says nothing of it.
/// </summary>
public class BudgetsStartupLogTests
{
    /// <summary>What the startup logs, given a check that counts or one that has nothing to count.</summary>
    private static List<(LogLevel Level, string Line)> LoggedWith(SpendTally? spending)
    {
        var lines = new LogLines();
        var services = new ServiceCollection()
            .AddSingleton(new BudgetCheck(new InMemoryBudgetStore(), spending, TimeProvider.System))
            .AddLogging(logging => logging.AddProvider(lines))
            .BuildServiceProvider();

        BudgetsStartup.SayWhenNothingIsCounted(services);
        return lines.Logged;
    }

    /// <summary>With no ledger, one warning names the settings; with one, nothing is said.</summary>
    [Test]
    public void AHostWithNoLedger_WarnsOnce_AndOneThatCounts_SaysNothing()
    {
        var blind = LoggedWith(null);
        var counting = LoggedWith(new SpendTally(new ListUsageSink(), TimeProvider.System, PriceTable.Empty));

        Assert.Multiple(() =>
        {
            Assert.That(blind,
                Is.EqualTo(new[] { (LogLevel.Warning, MessageText.Format(BudgetMessage.NoLedgerNothingStops)) }));
            Assert.That(blind[0].Line, Does.Contain("Agent:UsageLedger").And.Contain("Agent:LogDirectory"));
            Assert.That(counting, Is.Empty);
        });
    }

    /// <summary>Keeps each line logged, with its level.</summary>
    private sealed class LogLines : ILoggerProvider, ILogger
    {
        /// <summary>Each line logged, in order.</summary>
        public List<(LogLevel Level, string Line)> Logged { get; } = [];

        /// <summary>This, for every category.</summary>
        public ILogger CreateLogger(string categoryName) => this;

        /// <summary>No scopes are kept.</summary>
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        /// <summary>Every level is kept.</summary>
        public bool IsEnabled(LogLevel logLevel) => true;

        /// <summary>Keeps the line as written.</summary>
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Logged.Add((logLevel, formatter(state, exception)));

        /// <summary>Nothing to let go.</summary>
        public void Dispose()
        {
        }
    }
}
