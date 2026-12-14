using System.ComponentModel;
using LouisAgent.Choices;

namespace LouisAgent.Core.Config.Choices;

/// <summary>
/// Where the audit record's lines are kept (ADR 0024): files in a folder, or documents in a MongoDB database. A
/// writer's claim names its own, so a reader knows what the claim's other facts are about.
/// </summary>
[TypeConverter(typeof(SettingChoiceConverter<AuditStoreKind>))]
public enum AuditStoreKind
{
    /// <summary>The default: segment files in a folder.</summary>
    File,

    /// <summary>One document per line in a MongoDB collection.</summary>
    Mongo,
}
