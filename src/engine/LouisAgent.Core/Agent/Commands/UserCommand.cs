using System.ComponentModel;
using LouisAgent.Choices;

namespace LouisAgent.Core.Agent.Commands;

/// <summary>
/// The commands a person types in a chat, each with the name it is typed by and the line /help shows for it. /help
/// lists them in this order.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
internal enum UserCommand
{
    [WireName("/help")]
    [Description("- /help: lists what you can type")]
    Help,

    [WireName("/tools")]
    [Description("- /tools: lists the agent's tools, and which of them wait for your yes")]
    Tools,

    [WireName("/skills")]
    [Description("- /skills: lists the skills the agent made; /skills <Name> shows a waiting one")]
    Skills,

    [WireName("/approve")]
    [Description("- /approve <Name> <Hash>: gives a waiting skill to every chat")]
    Approve,

    [WireName("/reject")]
    [Description("- /reject <Name>: deletes a waiting skill")]
    Reject,

    [WireName("/usage")]
    [Description("- /usage: shows this session's tokens and cost")]
    Usage,
}
