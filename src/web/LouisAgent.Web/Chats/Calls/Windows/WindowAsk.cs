namespace LouisAgent.Web.Chats.Calls.Windows;

/// <summary>
/// The guide's ask handed to the window that shows its agent, with the secret of the visitor's chat it was asked
/// from, which the chat it opens answers to.
/// </summary>
/// <param name="Call">The guide's ask, as the stream gives it.</param>
/// <param name="Secret">The visitor's chat's secret; none for a chat opened with a key or by a person.</param>
public sealed record WindowAsk(Block Call, string? Secret);
