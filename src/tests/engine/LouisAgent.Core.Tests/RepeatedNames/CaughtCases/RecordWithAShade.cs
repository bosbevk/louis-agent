namespace LouisAgent.Core.Tests.RepeatedNames.CaughtCases;

/// <summary>
/// A record holding a shade, whose compiler-written text, its PrintMembers, writes the shade for a person and must be
/// left out of the scan.
/// </summary>
/// <param name="Shade">The shade the record holds.</param>
public sealed record RecordWithAShade(Shade Shade);
