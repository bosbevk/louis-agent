using LouisAgent.Choices;

namespace LouisAgent.Api.Sessions.Store.Records;

/// <summary>A part of how a chat opened that the store may hold in words that no longer read back.</summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
internal enum StoredField
{
    /// <summary>The model and the effort the chat runs on.</summary>
    [WireName("model and effort")] Pair,

    /// <summary>The format its events are written in.</summary>
    [WireName("format")] Format,
}
