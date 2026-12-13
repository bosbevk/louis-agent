namespace LouisAgent.Api.Sessions.Store.Records;

/// <summary>A part of a stored chat that doesn't read back, and the words the store holds for it.</summary>
/// <param name="Field">Which part it is.</param>
/// <param name="Words">What the store holds there, as it was kept.</param>
internal sealed record UnreadableStored(StoredField Field, string Words);
