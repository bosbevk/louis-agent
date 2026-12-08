using LouisAgent.Abstractions.Tools;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;

namespace LouisAgent.Core.Tests.Agent.Approvals;

/// <summary>
/// A destructive tool that keeps the amounts it paid, so a test sees whether a call ran, and with what.
/// </summary>
internal sealed class PayTools
{
    /// <summary>The amounts paid, in order.</summary>
    internal List<int> Paid { get; } = [];

    /// <summary>Pays the amount.</summary>
    [Description("Pays an amount.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string Pay([Description("The amount.")] int amount)
    {
        Paid.Add(amount);
        return $"paid {amount}";
    }
}
