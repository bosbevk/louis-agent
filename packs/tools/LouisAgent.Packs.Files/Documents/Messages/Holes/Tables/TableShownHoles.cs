namespace LouisAgent.Packs.Files.Documents.Messages.Holes.Tables;

/// <summary>
/// The sheet shown, the sheets there are, how many rows and columns it holds, and which rows this page shows.
/// </summary>
public sealed record TableShownHoles(string Sheet, string Sheets, int Rows, int Columns, int First, int Last);
