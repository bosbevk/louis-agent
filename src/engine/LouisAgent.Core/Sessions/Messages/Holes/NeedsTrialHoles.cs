using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Sessions.Replay;

namespace LouisAgent.Core.Sessions.Messages.Holes;

/// <summary>The replay mode that was given no trial to record into or read from.</summary>
public sealed record NeedsTrialHoles(WebReplayMode Mode);
