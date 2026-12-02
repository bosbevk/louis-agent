using System.ComponentModel;
using LouisAgent.Choices;

namespace LouisAgent.Core.Config.Choices;

/// <summary>
/// The format exchange rates come in, <c>Agent:RatesFormat</c> (ADR 0024), each turned into ours by its mapper.
/// </summary>
[TypeConverter(typeof(SettingChoiceConverter<RatesFormat>))]
public enum RatesFormat
{
    /// <summary>The default: Frankfurter's reply, the ECB's daily rates.</summary>
    Frankfurter,

    /// <summary>Our own rates.json format.</summary>
    [WireName("rates-json")] RatesJson,
}
