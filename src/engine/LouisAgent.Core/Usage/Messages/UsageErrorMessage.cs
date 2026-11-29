using LouisAgent.Composition.Messages;
using LouisAgent.Core.Usage.Messages.Holes;
using System.ComponentModel;

namespace LouisAgent.Core.Usage.Messages;

/// <summary>Exception texts for the usage ledger area: what is wrong and how to fix it.</summary>
public enum UsageErrorMessage
{
    [Description("{Path} line {Number} is not a usage record: {Reason}")]
    [Holes(typeof(NotAUsageRecordHoles))]
    NotAUsageRecord,
}
