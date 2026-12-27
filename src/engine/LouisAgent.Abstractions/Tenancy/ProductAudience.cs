using System.ComponentModel;
using LouisAgent.Choices;

namespace LouisAgent.Abstractions.Tenancy;

/// <summary>Whom a product is for.</summary>
[TypeConverter(typeof(SettingChoiceConverter<ProductAudience>))]
public enum ProductAudience
{
    /// <summary>People who pay to use it, or may: the default.</summary>
    Customers,

    /// <summary>The one who runs the host, and nobody else.</summary>
    Operator,
}
