using LouisAgent.Choices;

namespace LouisAgent.Core.Hosting.Builder;

/// <summary>What goes into the catalogue one by one, as the builder's refusals name it.</summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
public enum CatalogPart
{
    [WireName("pack")] Pack,
    [WireName("identity")] Identity
}
