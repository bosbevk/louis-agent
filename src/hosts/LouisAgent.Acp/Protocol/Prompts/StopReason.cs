using LouisAgent.Choices;

namespace LouisAgent.Acp.Protocol.Prompts;

/// <summary>Why a prompt's turn stopped, as the protocol names it in the answer to <c>session/prompt</c>.</summary>
/// <seealso href="https://agentclientprotocol.com/protocol/prompt-turn">ACP: the prompt turn, stop reasons</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
internal enum StopReason
{
    /// <summary>The turn ended as the model meant it to, a typed command's answer too.</summary>
    [WireName("end_turn")] EndTurn,

    /// <summary>Rider cancelled the turn.</summary>
    [WireName("cancelled")] Cancelled
}
