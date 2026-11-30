namespace LouisAgent.Packs.Files.Documents.Messages.Holes.Tables;

/// <summary>The sheet asked for that isn't there, and the sheets that are.</summary>
public sealed record TableSheetUnknownHoles(string Sheet, string Sheets);
