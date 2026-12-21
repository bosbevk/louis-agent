using System.Globalization;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Packs.Toolsets;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Listing.Reasons;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Mcp.Listing;

/// <summary>
/// What the last list said of a server, in one of five ways and no other: it hasn't answered, its tools were refused,
/// its key isn't approved, they were accepted, or they were accepted and it is silent now. A state never changes; the
/// next one replaces it.
/// </summary>
internal abstract record ServerState
{
    /// <summary>Only the states in here are states.</summary>
    private ServerState()
    {
    }

    /// <summary>What a person is told: why the tools are off, a word while they stay, or nothing.</summary>
    public abstract ToolsetReason? Reason { get; }

    /// <summary>
    /// The tools last accepted; none only when none ever were, and then the reason says they are off.
    /// </summary>
    public abstract IReadOnlyList<AIFunction> Tools { get; }

    /// <summary>No list came since the host started.</summary>
    public sealed record NotAnswered(string Server) : ServerState
    {
        /// <inheritdoc />
        public override ToolsetReason Reason
        {
            get
            {
                var notAnswered = new ServerNotAnsweredHoles(Server);
                return new ToolsetReason(MessageText.Format(McpServersErrorMessage.ServerNotAnswered, notAnswered),
                    IsOff: true);
            }
        }

        /// <inheritdoc />
        public override IReadOnlyList<AIFunction> Tools => [];
    }

    /// <summary>The last list isn't the one a person accepted.</summary>
    /// <param name="Hash">The hash of the refused list, which tells it from another.</param>
    /// <param name="Words">What is wrong and what to do about it.</param>
    /// <param name="Tools">The tools accepted before it, for a chat that was already opening.</param>
    public sealed record Refused(ServerToolsHash Hash, string Words, IReadOnlyList<AIFunction> Tools) : ServerState
    {
        /// <inheritdoc />
        public override ToolsetReason Reason => new(Words, IsOff: true);

        /// <inheritdoc />
        public override IReadOnlyList<AIFunction> Tools { get; } = Tools;
    }

    /// <summary>The server showed a key that isn't approved, so nothing was sent to it.</summary>
    /// <param name="Words">What a person is told: the pin seen and the setting to write it in.</param>
    /// <param name="Tools">The tools accepted before it, for a chat that was already opening.</param>
    public sealed record CertificateNotApproved(string Words, IReadOnlyList<AIFunction> Tools) : ServerState
    {
        /// <inheritdoc />
        public override ToolsetReason Reason => new(Words, IsOff: true);

        /// <inheritdoc />
        public override IReadOnlyList<AIFunction> Tools { get; } = Tools;
    }

    /// <summary>The last list is the one a person accepted.</summary>
    /// <param name="Tools">Its tools.</param>
    /// <param name="AnsweredAt">When it came.</param>
    public sealed record Accepted(IReadOnlyList<AIFunction> Tools, DateTimeOffset AnsweredAt) : ServerState
    {
        /// <inheritdoc />
        public override ToolsetReason? Reason => null;

        /// <inheritdoc />
        public override IReadOnlyList<AIFunction> Tools { get; } = Tools;
    }

    /// <summary>The last list that came was accepted, and the server gave none since.</summary>
    /// <param name="Server">The server's name in the settings.</param>
    /// <param name="Tools">The accepted tools, which stay.</param>
    /// <param name="AnsweredAt">When its last list came.</param>
    public sealed record Silent(string Server, IReadOnlyList<AIFunction> Tools, DateTimeOffset AnsweredAt) : ServerState
    {
        /// <summary>How a time is written for a person, always in UTC.</summary>
        private const string TimeFormat = "yyyy-MM-dd HH:mm 'UTC'";

        /// <inheritdoc />
        public override ToolsetReason Reason
        {
            get
            {
                string since = AnsweredAt.UtcDateTime.ToString(TimeFormat, CultureInfo.InvariantCulture);
                var silentSince = new ServerSilentSinceHoles(Server, since);
                return new ToolsetReason(MessageText.Format(McpServersErrorMessage.ServerSilentSince, silentSince),
                    IsOff: false);
            }
        }

        /// <inheritdoc />
        public override IReadOnlyList<AIFunction> Tools { get; } = Tools;
    }
}
